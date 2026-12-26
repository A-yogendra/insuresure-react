using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Rules;
using InsureSure.Infrastructure.Seed;

namespace InsureSure.Tests.Support;

/// <summary>
/// Fluent in-memory builder for a claim and everything around it. Defaults describe the Ravi scenario
/// (Family Shield ₹5L, 3-day stay in an ₹8,000/day room, appendicitis K35, all documents, consistent amounts).
/// Reference values (plans, categories, checklist, rule settings) come from the same seed lists the database uses.
/// </summary>
public sealed class ClaimScenario
{
    public static readonly DateTime Today = new(2026, 12, 25, 10, 0, 0);

    private static int _ids = 1000;
    private static int NextId() => Interlocked.Increment(ref _ids);

    public static readonly IReadOnlyList<BillCategory> Categories = ReferenceData.BillCategories().Select((c, i) => { c.CategoryId = i + 1; return c; }).ToList();
    public static readonly IReadOnlyList<DocumentType> DocTypes = ReferenceData.DocumentTypes().Select((d, i) => { d.DocTypeId = i + 1; return d; }).ToList();
    public static readonly IReadOnlyList<ClaimChecklistItem> Checklist = ReferenceData.Checklist().Select((c, i) => new ClaimChecklistItem
    {
        Id = i + 1, ClaimType = c.Type, DocTypeId = DocTypes.Single(d => d.Name == c.Doc).DocTypeId, IsMandatory = true,
        DocumentType = DocTypes.Single(d => d.Name == c.Doc)
    }).ToList();

    public static BillCategory Cat(string name) => Categories.Single(c => c.Name == name);
    public static DocumentType Doc(string name) => DocTypes.Single(d => d.Name == name);

    public Dictionary<string, string> SettingValues { get; } = ReferenceData.RuleSettings().ToDictionary(s => s.SettingKey, s => s.SettingValue);

    public InsurancePlan Plan { get; set; } = ReferenceData.Plans().Single(p => p.PlanName == ReferenceData.FamilyShield);
    public decimal SumInsured { get; set; } = 500000m;

    /// <summary>Policy-year rows, oldest first. The last one is the current row.</summary>
    public List<Policy> Policies { get; } = new();
    public Policy CurrentPolicy => Policies[^1];

    public PolicyMember Member { get; private set; } = null!;
    public Disease Disease { get; set; } = new() { DiseaseId = 1, Name = "Acute appendicitis", Icd10Code = "K35", Category = "Digestive" };
    public PermanentExclusion? Exclusion { get; set; }
    public PlanDiseaseRule? PlanDiseaseRule { get; set; }
    public Dictionary<int, decimal> ApprovedTotals { get; } = new();
    public DateTime Now { get; set; } = Today;

    public Claim Claim { get; private set; } = null!;
    public List<ClaimDocument> Documents { get; } = new();

    public ClaimScenario()
    {
        Plan.PlanId = 2;
        // Ravi: continuous cover for three policy years; first inception about 3 years ago.
        var firstStart = DateOnly.FromDateTime(Today).AddYears(-3).AddDays(30);
        CreatePolicyChain(firstStart, years: 3);
        StandardClaim();
        UploadAllDocuments();
    }

    // ---------------- policy ----------------
    public ClaimScenario CreatePolicyChain(DateOnly firstStart, int years, PolicyStatus currentStatus = PolicyStatus.Active)
    {
        Policies.Clear();
        Member = new PolicyMember { MemberId = NextId(), FullName = "Ravi Kumar", DateOfBirth = new DateOnly(1992, 5, 10), Gender = Gender.Male, Relationship = Relationship.Self, JoinedDate = firstStart };
        Policy? previous = null;
        for (var y = 0; y < years; y++)
        {
            var start = firstStart.AddYears(y);
            var p = new Policy
            {
                PolicyId = NextId(), PolicyNumber = $"POL-TEST-{y}", PlanId = Plan.PlanId, Plan = Plan, SumInsured = SumInsured,
                FirstInceptionDate = firstStart, StartDate = start, EndDate = start.AddYears(1).AddDays(-1),
                PreviousPolicyId = previous?.PolicyId, Status = y == years - 1 ? currentStatus : PolicyStatus.Expired
            };
            // Each row has its own member row (cloned on renewal); the claim's member is the current row's.
            var m = y == years - 1 ? Member : new PolicyMember { MemberId = NextId(), FullName = Member.FullName, DateOfBirth = Member.DateOfBirth, Relationship = Member.Relationship, JoinedDate = firstStart };
            m.PolicyId = p.PolicyId;
            m.Policy = p;
            p.Members.Add(m);
            Policies.Add(p);
            previous = p;
        }
        if (Claim != null) LinkClaimToCurrent();
        return this;
    }

    /// <summary>Links the claim to an earlier policy-year row (and that row's member), e.g. a claim against last year's expired policy.</summary>
    public ClaimScenario UseRow(int index)
    {
        var p = Policies[index];
        Member = p.Members.First();
        Claim.PolicyId = p.PolicyId;
        Claim.Policy = p;
        Claim.MemberId = Member.MemberId;
        Claim.Member = Member;
        return this;
    }

    public ClaimScenario WithFirstInception(DateOnly firstInception)
    {
        foreach (var p in Policies) p.FirstInceptionDate = firstInception;
        return this;
    }

    public ClaimScenario WithJoinedDate(DateOnly joined)
    {
        Member.JoinedDate = joined;
        return this;
    }

    public ClaimScenario WithPlan(InsurancePlan plan, decimal sumInsured)
    {
        plan.PlanId = Plan.PlanId;
        Plan = plan;
        SumInsured = sumInsured;
        foreach (var p in Policies) { p.Plan = plan; p.SumInsured = sumInsured; }
        return this;
    }

    public ClaimScenario WithDeclaredCondition(Disease disease)
    {
        Member.Conditions.Add(new MemberCondition { MemberId = Member.MemberId, DiseaseId = disease.DiseaseId, Disease = disease, DeclaredOn = Member.JoinedDate });
        return this;
    }

    public ClaimScenario WithApproved(decimal amount)
    {
        ApprovedTotals[CurrentPolicy.PolicyId] = (ApprovedTotals.TryGetValue(CurrentPolicy.PolicyId, out var a) ? a : 0m) + amount;
        return this;
    }

    public ClaimScenario WithSetting(string key, string value)
    {
        SettingValues[key] = value;
        return this;
    }

    // ---------------- claim ----------------
    public ClaimScenario StandardClaim()
    {
        var admission = Today.Date.AddDays(-6).AddHours(9.5);
        var discharge = Today.Date.AddDays(-3).AddHours(11);
        Claim = new Claim
        {
            ClaimId = NextId(), ClaimNumber = "CLM-TEST", ClaimType = ClaimType.Illness, AdmissionDate = admission, DischargeDate = discharge,
            EnteredBillTotal = 150000m, EnteredReceiptsTotal = 150000m, ClaimedAmount = 150000m, Status = ClaimStatus.Draft
        };
        LinkClaimToCurrent();
        var d = DateOnly.FromDateTime(admission);
        AddLine("Room Rent", 24000m, d, days: 3, rate: 8000m, description: "Private room");
        AddLine("Doctor/Surgeon Fees", 40000m, d.AddDays(1));
        AddLine("OT Charges", 30000m, d.AddDays(1));
        AddLine("Investigations", 20000m, d);
        AddLine("Pharmacy", 30000m, d.AddDays(2));
        AddLine("Consumables", 6000m, d.AddDays(2));
        return this;
    }

    private void LinkClaimToCurrent()
    {
        Claim.PolicyId = CurrentPolicy.PolicyId;
        Claim.Policy = CurrentPolicy;
        Claim.MemberId = Member.MemberId;
        Claim.Member = Member;
        Claim.DiseaseId = Disease.DiseaseId;
    }

    public ClaimScenario ClearLines()
    {
        Claim.BillItems.Clear();
        return this;
    }

    public ClaimScenario AddLine(string category, decimal billed, DateOnly? date = null, int? days = null, decimal? rate = null, string? description = null, int? nonPayableItemId = null)
    {
        var cat = Cat(category);
        Claim.BillItems.Add(new ClaimBillItem
        {
            BillItemId = NextId(), ClaimId = Claim.ClaimId, CategoryId = cat.CategoryId, Category = cat, Description = description ?? category,
            BillDate = date ?? DateOnly.FromDateTime(Claim.AdmissionDate), Days = days, RatePerDay = rate, BilledAmount = billed, NonPayableItemId = nonPayableItemId
        });
        return this;
    }

    /// <summary>Sets totals so that bill = receipts = claimed = sum of lines (a consistent claim).</summary>
    public ClaimScenario WithConsistentTotals()
    {
        var total = Claim.BillItems.Sum(b => b.BilledAmount);
        Claim.EnteredBillTotal = Claim.EnteredReceiptsTotal = Claim.ClaimedAmount = total;
        return this;
    }

    public ClaimScenario WithStay(DateTime admission, DateTime discharge)
    {
        Claim.AdmissionDate = admission;
        Claim.DischargeDate = discharge;
        foreach (var b in Claim.BillItems) b.BillDate = DateOnly.FromDateTime(admission);
        return this;
    }

    public ClaimScenario WithType(ClaimType type)
    {
        Claim.ClaimType = type;
        UploadAllDocuments();
        return this;
    }

    public ClaimScenario WithDisease(Disease disease)
    {
        Disease = disease;
        Claim.DiseaseId = disease.DiseaseId;
        return this;
    }

    // ---------------- documents ----------------
    public ClaimScenario UploadAllDocuments()
    {
        Documents.Clear();
        foreach (var c in Checklist.Where(c => c.ClaimType == Claim.ClaimType))
            Documents.Add(NewDoc(c.DocumentType!, QualityStatus.Ok));
        return this;
    }

    public ClaimScenario WithoutDocument(string docName)
    {
        Documents.RemoveAll(d => d.DocumentType!.Name == docName);
        return this;
    }

    public ClaimScenario WithPoorDocument(string docName)
    {
        foreach (var d in Documents.Where(d => d.DocumentType!.Name == docName))
        {
            d.QualityStatus = QualityStatus.Poor;
            d.Remarks = "Blurry (score 42 < 100)";
        }
        return this;
    }

    private ClaimDocument NewDoc(DocumentType type, QualityStatus quality) => new()
    {
        DocumentId = NextId(), ClaimId = Claim.ClaimId, DocTypeId = type.DocTypeId, DocumentType = type, OriginalFileName = type.Name + ".pdf",
        StoredFileName = Guid.NewGuid().ToString("N") + ".pdf", ContentType = "application/pdf", SizeBytes = 1000, UploadedOn = Today, QualityStatus = quality
    };

    // ---------------- build ----------------
    public ClaimAssessmentContext Build()
    {
        Claim.Disease = Disease;
        return new ClaimAssessmentContext
        {
            Now = Now,
            Settings = new RuleSettingsSnapshot(SettingValues),
            Claim = Claim,
            Member = Member,
            Disease = Disease,
            Plan = Plan,
            ClaimPolicy = Claim.Policy!,
            CustomerPolicies = Policies,
            ApprovedTotalsByPolicy = ApprovedTotals,
            PlanDiseaseRule = PlanDiseaseRule,
            Exclusion = Exclusion,
            Checklist = Checklist,
            Documents = Documents
        };
    }

    public InsureSure.Core.Interfaces.ClaimAssessment Assess() => new ClaimAssessmentService().Assess(Build());

    // ---------------- reference diseases ----------------
    public static Disease Cataract => new() { DiseaseId = 2, Name = "Senile cataract", Icd10Code = "H25", Category = "Eye", IsSpecificWaitingDisease = true, IsDayCare = true };
    public static Disease Diabetes => new() { DiseaseId = 3, Name = "Type 2 diabetes mellitus", Icd10Code = "E11", Category = "Endocrine" };
    public static Disease Fracture => new() { DiseaseId = 4, Name = "Fracture of forearm", Icd10Code = "S52", Category = "Injury", IsAccidentCode = true };
    public static Disease Cosmetic => new() { DiseaseId = 5, Name = "Cosmetic surgery", Icd10Code = "Z41.1", Category = "Other" };
    public static Disease Dengue => new() { DiseaseId = 6, Name = "Dengue fever", Icd10Code = "A90", Category = "Infectious" };
    public static Disease KneeOa => new() { DiseaseId = 7, Name = "Osteoarthritis of knee (knee replacement)", Icd10Code = "M17", Category = "Musculoskeletal", IsSpecificWaitingDisease = true };
}
