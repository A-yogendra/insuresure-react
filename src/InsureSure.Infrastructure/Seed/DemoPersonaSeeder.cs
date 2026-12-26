using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Core.Policies;
using InsureSure.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static InsureSure.Infrastructure.Seed.ReferenceData;

namespace InsureSure.Infrastructure.Seed;

/// <summary>Seeds the four demo personas of CLAUDE.md Section 10, each with a Customer login and a Draft claim.</summary>
public class DemoPersonaSeeder
{
    public const string RaviEmail = "ravi@insuresure.test";
    public const string PriyaEmail = "priya@insuresure.test";
    public const string SureshEmail = "suresh@insuresure.test";
    public const string AnitaEmail = "anita@insuresure.test";

    private readonly SeedHelpers _h;
    private readonly IFileStorageService _files;
    private readonly string _sampleDir;
    private readonly ILogger _log;

    public DemoPersonaSeeder(SeedHelpers helpers, IFileStorageService files, string sampleDocumentsDir, ILogger log)
    {
        _h = helpers;
        _files = files;
        _sampleDir = sampleDocumentsDir;
        _log = log;
    }

    private DateOnly Today => _h.Today;

    public async Task SeedAsync(string customerPassword, IReadOnlyList<ApplicationUser> officers)
    {
        if (await _h.Db.Customers.AnyAsync(c => c.Email == RaviEmail))
        {
            _log.LogInformation("Demo personas already seeded.");
            WriteSampleDocuments();
            return;
        }

        await SeedRaviAsync(customerPassword);
        await SeedPriyaAsync(customerPassword);
        await SeedSureshAsync(customerPassword);
        await SeedAnitaAsync(customerPassword, officers);
        WriteSampleDocuments();
        _log.LogInformation("Seeded demo personas Ravi, Priya, Suresh and Anita.");
    }

    // ---------------- Ravi: main demo (Section 11, scenario 1) ----------------
    private async Task SeedRaviAsync(string password)
    {
        var user = await _h.EnsureUserAsync(RaviEmail, "Ravi Kumar", AppRoles.Customer, password);
        var dob = Today.AddYears(-34).AddDays(-100);
        var customer = _h.NewCustomer(user, "Ravi Kumar", dob, Gender.Male, "Hyderabad", "9800000001");
        _h.Db.Customers.Add(customer);

        var firstStart = Today.AddYears(-3).AddDays(30);
        var rows = _h.CreatePolicyChain(customer, _h.Plans[FamilyShield], 500000m, firstStart, paidRows: 3, new[]
        {
            new SeedMember("Ravi Kumar", dob, Gender.Male, Relationship.Self),
            new SeedMember("Meena Kumar", Today.AddYears(-32).AddDays(-45), Gender.Female, Relationship.Spouse),
            new SeedMember("Aarav Kumar", Today.AddYears(-6).AddDays(-200), Gender.Male, Relationship.Son),
        });
        await _h.Db.SaveChangesAsync();

        var current = rows[^1];
        var admission = Today.AddDays(-6).ToDateTime(new TimeOnly(9, 30));
        var discharge = Today.AddDays(-3).ToDateTime(new TimeOnly(11, 0));
        var hospital = _h.Hospitals.First(h => h.Name == "Charminar Multispeciality Hospital");
        var claim = NewDraft(current, current.Members.First(m => m.Relationship == Relationship.Self), hospital, "K35", ClaimType.Illness,
            admission, discharge, billTotal: 150000m, receipts: 140000m, claimed: 150000m, new[]
            {
                new SeedLine("Room Rent", "Single private room (3 days × ₹8,000)", 24000m, Days: 3, Rate: 8000m),
                new SeedLine("Doctor/Surgeon Fees", "Surgeon, anaesthetist and consultant fees", 40000m),
                new SeedLine("OT Charges", "Operation theatre – laparoscopic appendicectomy", 30000m),
                new SeedLine("Investigations", "Blood tests, ultrasound abdomen, CT scan", 20000m),
                new SeedLine("Pharmacy", "Medicines and IV fluids", 30000m, DayOffset: 1),
                new SeedLine("Consumables", "Surgical consumables (gloves, masks, kits)", 6000m, DayOffset: 1),
            });
        await _h.Db.SaveChangesAsync();

        // Itemised final bill deliberately missing; discharge summary deliberately blurry; receipts total ₹1,40,000 ≠ ₹1,50,000.
        await AddDocsAsync(claim, "Ravi Kumar", new (string, bool)[]
        {
            (DocClaimForm, false), (DocDischargeSummary, true), (DocReceipts, false), (DocInvestigations, false),
            (DocPrescriptions, false), (DocIdProof, false), (DocBankDetails, false)
        }, hospital.Name, "Acute appendicitis (K35) – laparoscopic appendicectomy");
    }

    // ---------------- Priya: specific waiting period (cataract) ----------------
    private async Task SeedPriyaAsync(string password)
    {
        var user = await _h.EnsureUserAsync(PriyaEmail, "Priya Sharma", AppRoles.Customer, password);
        var dob = Today.AddYears(-41).AddDays(-20);
        var customer = _h.NewCustomer(user, "Priya Sharma", dob, Gender.Female, "Bengaluru", "9800000002");
        _h.Db.Customers.Add(customer);

        var rows = _h.CreatePolicyChain(customer, _h.Plans[PremiumPlus], 1000000m, Today.AddMonths(-2), paidRows: 1, new[]
        {
            new SeedMember("Priya Sharma", dob, Gender.Female, Relationship.Self),
            new SeedMember("Vikram Sharma", Today.AddYears(-43).AddDays(-90), Gender.Male, Relationship.Spouse),
        });
        await _h.Db.SaveChangesAsync();

        var policy = rows[0];
        var day = Today.AddDays(-9);
        var hospital = _h.Hospitals.First(h => h.Name == "Garden City Medical Centre");
        var claim = NewDraft(policy, policy.Members.First(m => m.Relationship == Relationship.Self), hospital, "H25", ClaimType.DayCare,
            day.ToDateTime(new TimeOnly(8, 0)), day.ToDateTime(new TimeOnly(17, 30)), 54000m, 54000m, 54000m, new[]
            {
                new SeedLine("Other", "Day-care bed charges", 3000m),
                new SeedLine("Doctor/Surgeon Fees", "Ophthalmic surgeon fees", 15000m),
                new SeedLine("OT Charges", "Phacoemulsification – theatre charges", 12000m),
                new SeedLine("Implants", "Foldable intraocular lens", 18000m),
                new SeedLine("Pharmacy", "Eye drops and medicines", 3500m),
                new SeedLine("Investigations", "Pre-operative tests, biometry", 2500m),
            });
        await _h.Db.SaveChangesAsync();
        await AddDocsAsync(claim, "Priya Sharma", new (string, bool)[]
        {
            (DocClaimForm, false), (DocDayCareSummary, false), (DocFinalBill, false), (DocReceipts, false),
            (DocInvestigations, false), (DocPrescriptions, false), (DocIdProof, false), (DocBankDetails, false)
        }, hospital.Name, "Senile cataract (H25) – phacoemulsification, right eye");
    }

    // ---------------- Suresh: pre-existing disease waiting (diabetes) ----------------
    private async Task SeedSureshAsync(string password)
    {
        var user = await _h.EnsureUserAsync(SureshEmail, "Suresh Reddy", AppRoles.Customer, password);
        var dob = Today.AddYears(-48).AddDays(-150);
        var customer = _h.NewCustomer(user, "Suresh Reddy", dob, Gender.Male, "Chennai", "9800000003");
        _h.Db.Customers.Add(customer);

        var rows = _h.CreatePolicyChain(customer, _h.Plans[BasicCare], 500000m, Today.AddYears(-1).AddDays(20), paidRows: 1, new[]
        {
            new SeedMember("Suresh Reddy", dob, Gender.Male, Relationship.Self, new[] { "E11" }),
        });
        await _h.Db.SaveChangesAsync();

        var policy = rows[0];
        var hospital = _h.Hospitals.First(h => h.Name == "Adyar River Medical Centre");
        var claim = NewDraft(policy, policy.Members.First(), hospital, "E11", ClaimType.Illness,
            Today.AddDays(-8).ToDateTime(new TimeOnly(10, 0)), Today.AddDays(-5).ToDateTime(new TimeOnly(12, 0)), 48500m, 48500m, 48500m, new[]
            {
                new SeedLine("Room Rent", "Semi-private room (3 days × ₹3,500)", 10500m, Days: 3, Rate: 3500m),
                new SeedLine("Doctor/Surgeon Fees", "Diabetologist consultations", 12000m),
                new SeedLine("Investigations", "HbA1c, blood sugar profile, renal panel", 9000m),
                new SeedLine("Pharmacy", "Insulin and medicines", 14000m, DayOffset: 1),
                new SeedLine("Nursing", "Nursing charges", 3000m, DayOffset: 2),
            });
        await _h.Db.SaveChangesAsync();
        await AddDocsAsync(claim, "Suresh Reddy", IllnessDocs(), hospital.Name, "Type 2 diabetes mellitus (E11) – uncontrolled hyperglycaemia");
    }

    // ---------------- Anita: sum insured exhausted ----------------
    private async Task SeedAnitaAsync(string password, IReadOnlyList<ApplicationUser> officers)
    {
        var user = await _h.EnsureUserAsync(AnitaEmail, "Anita Desai", AppRoles.Customer, password);
        var dob = Today.AddYears(-55).AddDays(-60);
        var customer = _h.NewCustomer(user, "Anita Desai", dob, Gender.Female, "Pune", "9800000004");
        _h.Db.Customers.Add(customer);

        var rows = _h.CreatePolicyChain(customer, _h.Plans[BasicCare], 300000m, Today.AddYears(-1).AddMonths(-8), paidRows: 2, new[]
        {
            new SeedMember("Anita Desai", dob, Gender.Female, Relationship.Self),
        });
        await _h.Db.SaveChangesAsync();

        var current = rows[^1];
        var member = current.Members.First();
        var officer = officers[0];

        // Two approved claims in the current policy year use the full ₹3,00,000.
        var a = NewDecided(current, member, _h.Hospitals.First(h => h.Name == "Koregaon Park Medical Centre"), "I21",
            current.StartDate.AddDays(40), 6, 180000m, officer.Id, user.Id, new[]
            {
                new SeedLine("ICU Charges", "Cardiac ICU (2 days × ₹6,000)", 12000m, Days: 2, Rate: 6000m),
                new SeedLine("Room Rent", "Private room (4 days × ₹3,000)", 12000m, Days: 4, Rate: 3000m, DayOffset: 2),
                new SeedLine("Doctor/Surgeon Fees", "Cardiologist and interventional fees", 55000m),
                new SeedLine("Implants", "Drug-eluting stent", 60000m),
                new SeedLine("Investigations", "Angiography, echo, troponin", 21000m),
                new SeedLine("Pharmacy", "Medicines", 20000m, DayOffset: 3),
            });
        var b = NewDecided(current, member, _h.Hospitals.First(h => h.Name == "Kothrud Care Hospital"), "K81.0",
            current.StartDate.AddDays(150), 4, 120000m, officer.Id, user.Id, new[]
            {
                new SeedLine("Room Rent", "Private room (4 days × ₹3,000)", 12000m, Days: 4, Rate: 3000m),
                new SeedLine("Doctor/Surgeon Fees", "Surgeon and anaesthetist fees", 45000m),
                new SeedLine("OT Charges", "Laparoscopic cholecystectomy – theatre", 30000m),
                new SeedLine("Investigations", "Ultrasound, LFT, MRCP", 15000m),
                new SeedLine("Pharmacy", "Medicines", 18000m, DayOffset: 1),
            });

        var hospital = _h.Hospitals.First(h => h.Name == "Aundh Sahyadri Clinic");
        var draft = NewDraft(current, member, hospital, "J18", ClaimType.Illness,
            Today.AddDays(-7).ToDateTime(new TimeOnly(14, 0)), Today.AddDays(-3).ToDateTime(new TimeOnly(10, 30)), 62000m, 62000m, 62000m, new[]
            {
                new SeedLine("Room Rent", "Private room (4 days × ₹2,800)", 11200m, Days: 4, Rate: 2800m),
                new SeedLine("Doctor/Surgeon Fees", "Pulmonologist fees", 16000m),
                new SeedLine("Investigations", "Chest X-ray, CT chest, cultures", 12800m),
                new SeedLine("Pharmacy", "Antibiotics and nebulisation", 18000m, DayOffset: 1),
                new SeedLine("Nursing", "Nursing charges", 4000m, DayOffset: 2),
            });
        await _h.Db.SaveChangesAsync();
        await AddDocsAsync(draft, "Anita Desai", IllnessDocs(), hospital.Name, "Pneumonia (J18) – inpatient antibiotic therapy");
    }

    // ---------------- helpers ----------------
    private static (string, bool)[] IllnessDocs() => new (string, bool)[]
    {
        (DocClaimForm, false), (DocDischargeSummary, false), (DocFinalBill, false), (DocReceipts, false),
        (DocInvestigations, false), (DocPrescriptions, false), (DocIdProof, false), (DocBankDetails, false)
    };

    private Claim NewDraft(Policy policy, PolicyMember member, Hospital hospital, string icd, ClaimType type, DateTime admission, DateTime discharge,
        decimal billTotal, decimal receipts, decimal claimed, IEnumerable<SeedLine> lines)
    {
        var claim = new Claim
        {
            ClaimNumber = ReferenceNumbers.Claim(DateOnly.FromDateTime(discharge), _h.Rng),
            Policy = policy, Member = member, Hospital = hospital, Disease = _h.DiseaseByIcd[icd], ClaimType = type,
            AdmissionDate = admission, DischargeDate = discharge,
            EnteredBillTotal = billTotal, EnteredReceiptsTotal = receipts, ClaimedAmount = claimed,
            Status = ClaimStatus.Draft, CreatedOn = discharge.AddDays(1)
        };
        foreach (var line in _h.BuildLines(DateOnly.FromDateTime(admission), lines)) claim.BillItems.Add(line);
        claim.StatusHistory.Add(new ClaimStatusHistory
        {
            Claim = claim, OldStatus = null, NewStatus = ClaimStatus.Draft, ChangedBy = policy.Customer!.UserId,
            ChangedOn = claim.CreatedOn, Remarks = "Claim created"
        });
        _h.Db.Claims.Add(claim);
        return claim;
    }

    private Claim NewDecided(Policy policy, PolicyMember member, Hospital hospital, string icd, DateOnly admissionDay, int days, decimal approved,
        string officerId, string customerUserId, IEnumerable<SeedLine> lines)
    {
        var admission = admissionDay.ToDateTime(new TimeOnly(11, 0));
        var discharge = admissionDay.AddDays(days).ToDateTime(new TimeOnly(12, 0));
        var items = _h.BuildLines(admissionDay, lines);
        var total = items.Sum(i => i.BilledAmount);
        foreach (var i in items)
        {
            i.PayableAmount = i.BilledAmount;
            i.DeductedAmount = 0;
        }
        var created = discharge.AddDays(2);
        var claim = new Claim
        {
            ClaimNumber = ReferenceNumbers.Claim(admissionDay, _h.Rng),
            Policy = policy, Member = member, Hospital = hospital, Disease = _h.DiseaseByIcd[icd], ClaimType = ClaimType.Illness,
            AdmissionDate = admission, DischargeDate = discharge,
            EnteredBillTotal = total, EnteredReceiptsTotal = total, ClaimedAmount = total,
            EligibilityResult = EligibilityResult.Eligible, LikelihoodScore = 92, ScoreBand = ScoreBand.High,
            EstimatedPayable = approved, CustomerPays = Math.Max(0, total - approved), ApprovedAmount = approved,
            Status = ClaimStatus.Approved, AssignedOfficerId = officerId,
            CreatedOn = created, LastAssessedOn = created, SubmittedOn = created.AddHours(2)
        };
        foreach (var i in items) claim.BillItems.Add(i);
        AddHistory(claim, customerUserId, officerId, created, ClaimStatus.Approved, approved, "Approved in full.");
        _h.Db.Claims.Add(claim);
        return claim;
    }

    public static void AddHistory(Claim claim, string customerUserId, string officerId, DateTime created, ClaimStatus final, decimal? approved, string remarks)
    {
        var steps = new List<(ClaimStatus? Old, ClaimStatus New, string By, DateTime On, string Remark)>
        {
            (null, ClaimStatus.Draft, customerUserId, created, "Claim created"),
            (ClaimStatus.Draft, ClaimStatus.Ready, customerUserId, created.AddMinutes(30), "Readiness check passed"),
            (ClaimStatus.Ready, ClaimStatus.Submitted, customerUserId, created.AddHours(2), "Submitted by customer"),
        };
        if (final is ClaimStatus.UnderReview or ClaimStatus.Approved or ClaimStatus.PartiallyApproved or ClaimStatus.Rejected)
            steps.Add((ClaimStatus.Submitted, ClaimStatus.UnderReview, officerId, created.AddDays(1), "Opened by officer"));
        if (final is ClaimStatus.Approved or ClaimStatus.PartiallyApproved or ClaimStatus.Rejected)
            steps.Add((ClaimStatus.UnderReview, final, officerId, created.AddDays(3),
                approved.HasValue ? $"{remarks} Approved amount ₹{approved.Value:N0}." : remarks));

        foreach (var s in steps)
        {
            claim.StatusHistory.Add(new ClaimStatusHistory { Claim = claim, OldStatus = s.Old, NewStatus = s.New, ChangedBy = s.By, ChangedOn = s.On, Remarks = s.Remark });
        }
    }

    private async Task AddDocsAsync(Claim claim, string patient, IEnumerable<(string DocType, bool Blurry)> docs, string hospital, string diagnosis)
    {
        foreach (var (docType, blurry) in docs)
        {
            var lines = DocumentLines(docType, claim, patient, hospital, diagnosis);
            byte[] bytes;
            string fileName;
            if (docType == DocFinalBill)
            {
                bytes = FinalBillFor(claim, patient, hospital);
                fileName = "final-bill.pdf";
            }
            else
            {
                bytes = blurry ? SampleDocumentFactory.BlurryPng(docType.ToUpperInvariant(), lines) : SampleDocumentFactory.ClearPng(docType.ToUpperInvariant(), lines);
                fileName = docType.ToLowerInvariant().Replace(' ', '-').Replace("/", "").Replace("(", "").Replace(")", "") + ".png";
            }

            using var ms = new MemoryStream(bytes);
            var stored = await _files.SaveAsync(claim.ClaimId, ms, fileName, maxBytes: 50L * 1024 * 1024);
            claim.Documents.Add(new ClaimDocument
            {
                ClaimId = claim.ClaimId, DocTypeId = _h.DocTypes[docType].DocTypeId, OriginalFileName = fileName,
                StoredFileName = stored.StoredFileName, ContentType = stored.ContentType, SizeBytes = stored.SizeBytes,
                UploadedOn = claim.CreatedOn.AddMinutes(10), QualityStatus = QualityStatus.NotChecked
            });
        }
        await _h.Db.SaveChangesAsync();
    }

    private static byte[] FinalBillFor(Claim claim, string patient, string hospital) =>
        SampleDocumentFactory.FinalBillPdf(hospital, patient, "FB-" + claim.ClaimNumber[^6..], DateOnly.FromDateTime(claim.DischargeDate),
            claim.BillItems.Select(b => (b.Description, b.BilledAmount)));

    private static List<string> DocumentLines(string docType, Claim claim, string patient, string hospital, string diagnosis) => new()
    {
        $"Patient: {patient}",
        $"Hospital: {hospital}",
        $"Admission: {claim.AdmissionDate:dd MMM yyyy HH:mm}",
        $"Discharge: {claim.DischargeDate:dd MMM yyyy HH:mm}",
        $"Diagnosis: {diagnosis}",
        $"Document: {docType}",
        docType == DocReceipts ? $"Receipts total: Rs. {claim.EnteredReceiptsTotal:N2}" : $"Bill total: Rs. {claim.EnteredBillTotal:N2}",
        "Treating doctor: Dr. A. Sample (Reg. No. DEMO-0001)",
        "This page was generated for the InsureSure demo.",
    };

    /// <summary>Files the demo user uploads to fix Ravi's claim (App_Data/sample-documents).</summary>
    private void WriteSampleDocuments()
    {
        Directory.CreateDirectory(_sampleDir);
        var finalBill = Path.Combine(_sampleDir, "Ravi_Final_Bill_With_Breakup.pdf");
        if (!File.Exists(finalBill))
        {
            var items = new (string, decimal)[]
            {
                ("Single private room (3 days x Rs. 8,000)", 24000m), ("Surgeon, anaesthetist and consultant fees", 40000m),
                ("Operation theatre - laparoscopic appendicectomy", 30000m), ("Blood tests, ultrasound abdomen, CT scan", 20000m),
                ("Medicines and IV fluids", 30000m), ("Surgical consumables (gloves, masks, kits)", 6000m)
            };
            File.WriteAllBytes(finalBill, SampleDocumentFactory.FinalBillPdf("Charminar Multispeciality Hospital", "Ravi Kumar", "FB-DEMO01", Today.AddDays(-3), items));
        }

        var discharge = Path.Combine(_sampleDir, "Ravi_Discharge_Summary_Clear.png");
        if (!File.Exists(discharge))
        {
            File.WriteAllBytes(discharge, SampleDocumentFactory.ClearPng("DISCHARGE SUMMARY", new[]
            {
                "Patient: Ravi Kumar", "Hospital: Charminar Multispeciality Hospital",
                "Diagnosis: Acute appendicitis (K35)", "Procedure: Laparoscopic appendicectomy",
                "Condition at discharge: Stable", "Follow-up: 7 days", "Rescanned copy – clear and readable"
            }));
        }

        var blurry = Path.Combine(_sampleDir, "Sample_Blurry_Scan.png");
        if (!File.Exists(blurry))
        {
            File.WriteAllBytes(blurry, SampleDocumentFactory.BlurryPng("BLURRY SCAN", new[] { "This sample should be flagged as Poor quality." }));
        }
    }
}
