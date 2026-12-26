using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Policies;
using InsureSure.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using static InsureSure.Infrastructure.Seed.ReferenceData;

namespace InsureSure.Infrastructure.Seed;

/// <summary>
/// Generates repeatable synthetic history (fixed random seed): 80 customers, policy renewal chains back-dated 0–5 years,
/// ~200 members (~25% with declared conditions) and 400 historical claims with bill items and status history.
/// All names are fictional; e-mail addresses use the reserved example.com domain and the accounts have no password.
/// </summary>
public class SyntheticDataGenerator
{
    public const int CustomerCount = 80;
    public const int ClaimCount = 400;
    public const int QueuedClaimCount = 14;
    public const string EmailDomain = "@example.com";

    private static readonly string[] MaleNames = { "Arjun", "Rohan", "Vivek", "Karthik", "Anil", "Sanjay", "Manoj", "Deepak", "Nikhil", "Rakesh",
        "Varun", "Siddharth", "Prakash", "Ganesh", "Harish", "Ajay", "Naveen", "Mohan", "Kiran", "Sunil" };
    private static readonly string[] FemaleNames = { "Lakshmi", "Divya", "Sneha", "Kavitha", "Pooja", "Swati", "Neha", "Radha", "Shalini", "Asha",
        "Revathi", "Meera", "Anjali", "Bhavana", "Geeta", "Nandini", "Sowmya", "Tara", "Usha", "Vidya" };
    private static readonly string[] Surnames = { "Iyer", "Nair", "Rao", "Patil", "Kulkarni", "Joshi", "Menon", "Pillai", "Reddy", "Naidu",
        "Shetty", "Gowda", "Deshpande", "Bhat", "Chatterjee", "Mehta", "Verma", "Saxena", "Kapoor", "Mishra" };
    private static readonly string[] Cities = { "Hyderabad", "Bengaluru", "Chennai", "Pune", "Mumbai" };

    private static readonly string[] CommonIcds = { "K35", "A90", "A01.0", "J18", "B50", "A09", "N39.0", "J20", "B34.9", "A92.0", "K81.0", "K85",
        "L03", "B15", "I21", "I63", "I50", "U07.1", "J11", "A41.9", "N10", "K27", "K56", "G43", "A27", "E86", "A05", "J03", "I20", "J46", "J90", "A75.3" };
    private static readonly string[] SpecificIcds = { "H25", "K40", "M17", "N20", "K64", "K80", "N40", "I83", "J34.2", "D25", "N43" };
    private static readonly string[] DayCareIcds = { "Z51.1", "Z49", "L72.1", "D17", "K63.5", "H65", "G56.0", "N85.0" };
    private static readonly string[] InjuryIcds = { "S06", "S42", "S52", "S62", "S72", "S82", "S83", "S92", "T07", "S22", "T24", "T63.0" };
    private static readonly string[] ChronicIcds = { "E11", "I10", "J45", "E03", "I25", "N18", "M05", "E78", "J44", "G40", "K74", "E66" };

    private readonly SeedHelpers _h;
    private readonly ILogger _log;

    public SyntheticDataGenerator(SeedHelpers helpers, ILogger log)
    {
        _h = helpers;
        _log = log;
    }

    private Random Rng => _h.Rng;

    public async Task GenerateAsync(IReadOnlyList<ApplicationUser> officers)
    {
        if (await _h.Db.Customers.CountAsync(c => c.Email.EndsWith(EmailDomain)) >= CustomerCount)
        {
            _log.LogInformation("Synthetic data already generated.");
            return;
        }

        var chains = new List<(Customer Customer, List<Policy> Rows)>();
        for (var i = 1; i <= CustomerCount; i++)
        {
            chains.Add(await CreateCustomerAsync(i));
            if (i % 20 == 0) await _h.Db.SaveChangesAsync();
        }
        await _h.Db.SaveChangesAsync();

        var remainingSi = chains.SelectMany(c => c.Rows).ToDictionary(p => p, p => p.SumInsured);
        var made = 0;
        var attempts = 0;
        while (made < ClaimCount - QueuedClaimCount && attempts++ < 20000)
        {
            var (customer, rows) = _h.Pick(chains);
            var paid = rows.Where(r => r.Status is PolicyStatus.Active or PolicyStatus.Expired && r.StartDate.AddDays(35) < _h.Today.AddDays(-25)).ToList();
            if (paid.Count == 0) continue;
            var row = _h.Pick(paid);
            var latest = Min(row.EndDate, _h.Today.AddDays(-25));
            var earliest = row.StartDate.AddDays(5);
            if (latest <= earliest) continue;
            var admissionDay = earliest.AddDays(Rng.Next(latest.DayNumber - earliest.DayNumber));
            if (CreateHistoricClaim(customer, row, admissionDay, officers, remainingSi, queued: false)) made++;
        }

        // A handful of recent claims waiting in the officer queue.
        var queued = 0;
        attempts = 0;
        while (queued < QueuedClaimCount && attempts++ < 5000)
        {
            var (customer, rows) = _h.Pick(chains);
            var row = rows.FirstOrDefault(r => r.Status == PolicyStatus.Active && r.StartDate < _h.Today.AddDays(-45));
            if (row == null) continue;
            var admissionDay = _h.Today.AddDays(-Rng.Next(6, 18));
            if (CreateHistoricClaim(customer, row, admissionDay, officers, remainingSi, queued: true)) queued++;
        }

        await _h.Db.SaveChangesAsync();
        _log.LogInformation("Generated {Customers} synthetic customers and {Claims} historical claims.", CustomerCount, made + queued);
    }

    private async Task<(Customer, List<Policy>)> CreateCustomerAsync(int index)
    {
        var male = Rng.Next(2) == 0;
        var first = male ? _h.Pick(MaleNames) : _h.Pick(FemaleNames);
        var last = _h.Pick(Surnames);
        var name = $"{first} {last}";
        var email = $"{first}.{last}{index:D2}{EmailDomain}".ToLowerInvariant();
        var user = await _h.EnsureUserAsync(email, name, AppRoles.Customer, password: null);

        var roll = Rng.NextDouble();
        var planName = roll < 0.25 ? BasicCare : roll < 0.65 ? FamilyShield : roll < 0.87 ? PremiumPlus : SeniorSecure;
        var plan = _h.Plans[planName];
        var si = _h.Pick(SumInsuredOptions);

        // Back-date the first inception by 0–5 years.
        var yearsBack = Rng.Next(0, 6);
        var firstStart = _h.Today.AddYears(-yearsBack).AddDays(-Rng.Next(10, 330));
        var paidRows = 0;
        while (firstStart.AddYears(paidRows) <= _h.Today) paidRows++;

        // ~8% of chains stop renewing: the last paid year expires and the unpaid renewal offer lapses.
        var lapsed = paidRows >= 2 && Rng.NextDouble() < 0.08;
        if (lapsed) paidRows -= 1;

        var selfAge = planName == SeniorSecure ? Rng.Next(60, 73) : Rng.Next(24, 58);
        var selfDob = firstStart.AddYears(-selfAge).AddDays(-Rng.Next(0, 360));
        var members = new List<SeedMember> { new(name, selfDob, male ? Gender.Male : Gender.Female, Relationship.Self, Conditions()) };

        if (plan.PlanType == PlanType.Floater)
        {
            if (Rng.NextDouble() < 0.8)
            {
                var spouseFirst = male ? _h.Pick(FemaleNames) : _h.Pick(MaleNames);
                var spouseDob = selfDob.AddYears(Rng.Next(-4, 5)).AddDays(Rng.Next(0, 200));
                if (PremiumCalculator.AgeOn(spouseDob, firstStart) > 64) spouseDob = firstStart.AddYears(-60);
                members.Add(new SeedMember($"{spouseFirst} {last}", spouseDob, male ? Gender.Female : Gender.Male, Relationship.Spouse, Conditions()));
            }
            else if (Rng.NextDouble() < 0.35 && selfAge <= 38)
            {
                var parentIsFather = Rng.Next(2) == 0;
                var parentDob = selfDob.AddYears(-Rng.Next(24, 28));
                members.Add(new SeedMember($"{(parentIsFather ? _h.Pick(MaleNames) : _h.Pick(FemaleNames))} {last}", parentDob,
                    parentIsFather ? Gender.Male : Gender.Female, parentIsFather ? Relationship.Father : Relationship.Mother, Conditions()));
            }

            var children = Rng.Next(0, 4);
            for (var c = 0; c < children; c++)
            {
                var isSon = Rng.Next(2) == 0;
                var childAge = Rng.Next(1, Math.Max(2, Math.Min(22, selfAge - 20)));
                // Occasionally a child is added at a later renewal (waiting periods then run from that JoinedDate).
                var joinsAt = paidRows >= 2 && Rng.NextDouble() < 0.15 ? Rng.Next(1, paidRows) : 0;
                var childDob = firstStart.AddYears(-childAge).AddDays(-Rng.Next(0, 300));
                members.Add(new SeedMember($"{(isSon ? _h.Pick(MaleNames) : _h.Pick(FemaleNames))} {last}", childDob,
                    isSon ? Gender.Male : Gender.Female, isSon ? Relationship.Son : Relationship.Daughter, Conditions(child: true), joinsAt));
            }
        }

        var customer = _h.NewCustomer(user, name, selfDob, male ? Gender.Male : Gender.Female, _h.Pick(Cities), $"98{Rng.Next(10000000, 99999999)}");
        _h.Db.Customers.Add(customer);
        var rows = _h.CreatePolicyChain(customer, plan, si, firstStart, paidRows, members, lapsedRenewal: lapsed);
        return (customer, rows);
    }

    private string[]? Conditions(bool child = false)
    {
        if (Rng.NextDouble() >= (child ? 0.12 : 0.36)) return null;
        return new[] { child ? "J45" : _h.Pick(ChronicIcds) };
    }

    private bool CreateHistoricClaim(Customer customer, Policy row, DateOnly admissionDay, IReadOnlyList<ApplicationUser> officers,
        Dictionary<Policy, decimal> remainingSi, bool queued)
    {
        var eligibleMembers = row.Members.Where(m => m.JoinedDate < admissionDay).ToList();
        if (eligibleMembers.Count == 0) return false;
        var member = _h.Pick(eligibleMembers);

        var r = Rng.NextDouble();
        ClaimType type;
        string icd;
        if (r < 0.66) { type = ClaimType.Illness; icd = _h.Pick(CommonIcds); }
        else if (r < 0.76) { type = ClaimType.Accident; icd = _h.Pick(InjuryIcds); }
        else if (r < 0.86) { type = ClaimType.DayCare; icd = _h.Pick(DayCareIcds); }
        else if (r < 0.94) { type = ClaimType.Illness; icd = _h.Pick(SpecificIcds); }
        else
        {
            var declared = member.Conditions.FirstOrDefault();
            type = ClaimType.Illness;
            icd = declared?.Disease?.Icd10Code ?? _h.Pick(CommonIcds);
        }
        var disease = _h.DiseaseByIcd[icd];

        var hospitalsInCity = _h.Hospitals.Where(h => h.City == customer.City).ToList();
        var hospital = _h.Pick(hospitalsInCity.Count > 0 ? hospitalsInCity : _h.Hospitals);

        DateTime admission, discharge;
        var lines = new List<SeedLine>();
        if (type == ClaimType.DayCare || disease.IsDayCare && Rng.NextDouble() < 0.7)
        {
            type = disease.IsDayCare ? ClaimType.DayCare : type;
            admission = admissionDay.ToDateTime(new TimeOnly(8 + Rng.Next(0, 3), 0));
            discharge = admission.AddHours(5 + Rng.Next(0, 6));
            lines.Add(new SeedLine("Other", "Day-care bed charges", Money(1500, 4000)));
            lines.Add(new SeedLine("Doctor/Surgeon Fees", "Specialist fees", Money(5000, 25000)));
            lines.Add(new SeedLine("Pharmacy", "Medicines", Money(2000, 30000)));
            lines.Add(new SeedLine("Investigations", "Pre-procedure tests", Money(1000, 6000)));
        }
        else
        {
            var days = Rng.Next(1, 7);
            admission = admissionDay.ToDateTime(new TimeOnly(Rng.Next(6, 22), Rng.Next(0, 60)));
            discharge = admissionDay.AddDays(days).ToDateTime(new TimeOnly(Rng.Next(9, 18), Rng.Next(0, 60)));
            var rate = decimal.Round(hospital.StandardRoomRate * (decimal)(0.8 + Rng.NextDouble() * 0.5) / 500m, 0) * 500m;
            var icuDays = Rng.NextDouble() < 0.12 && days >= 2 ? 1 : 0;
            if (icuDays > 0) lines.Add(new SeedLine("ICU Charges", $"ICU ({icuDays} day)", rate * 2.5m * icuDays, icuDays, rate * 2.5m));
            lines.Add(new SeedLine("Room Rent", $"Room ({days - icuDays} days × ₹{rate:N0})", rate * (days - icuDays), days - icuDays, rate, icuDays));
            lines.Add(new SeedLine("Doctor/Surgeon Fees", "Doctor and surgeon fees", Money(8000, 60000)));
            if (Rng.NextDouble() < 0.45) lines.Add(new SeedLine("OT Charges", "Operation theatre charges", Money(15000, 70000)));
            lines.Add(new SeedLine("Investigations", "Laboratory and imaging", Money(3000, 25000)));
            lines.Add(new SeedLine("Pharmacy", "Medicines and fluids", Money(4000, 40000), DayOffset: Math.Min(1, days)));
            lines.Add(new SeedLine("Consumables", "Consumables", Money(800, 7000), DayOffset: Math.Min(1, days)));
            if (Rng.NextDouble() < 0.3) lines.Add(new SeedLine("Nursing", "Nursing charges", Money(1000, 6000), DayOffset: Math.Min(1, days)));
        }

        var items = _h.BuildLines(admissionDay, lines);
        var plan = row.Plan!;
        var wardCap = row.SumInsured * plan.RoomRentPercent / 100m;
        var ward = items.FirstOrDefault(i => i.Category!.IsRoomRent);
        var ratio = ward?.RatePerDay is > 0 ? Math.Min(1m, wardCap / ward.RatePerDay.Value) : 1m;
        foreach (var i in items)
        {
            if (i.Category!.IsNonPayable) { i.PayableAmount = 0; i.DeductionReason = "Non-payable item"; }
            else if (i.Category.IsRoomOrIcu)
            {
                var cap = i.Category.IsIcu ? row.SumInsured * plan.IcuRentPercent / 100m : wardCap;
                i.PayableAmount = i.Days!.Value * Math.Min(i.RatePerDay!.Value, cap);
                if (i.PayableAmount < i.BilledAmount) i.DeductionReason = $"Room rent capped at ₹{cap:N0}/day";
            }
            else if (i.Category.IsProportionateApplicable && ratio < 1m)
            {
                i.PayableAmount = decimal.Round(i.BilledAmount * ratio, 2);
                i.DeductionReason = $"Proportionate deduction ({(1 - ratio) * 100m:0.##}%)";
            }
            else i.PayableAmount = i.BilledAmount;
            i.DeductedAmount = i.BilledAmount - i.PayableAmount;
        }

        var total = items.Sum(i => i.BilledAmount);
        var subtotal = items.Sum(i => i.PayableAmount);
        var afterDeductible = Math.Max(0, subtotal - plan.Deductible);
        var estimate = decimal.Round(afterDeductible - afterDeductible * plan.CoPayPercent / 100m, 2);
        estimate = Math.Min(estimate, remainingSi[row]);

        var created = discharge.AddDays(Rng.Next(1, 6));
        var officer = _h.Pick(officers);
        ClaimStatus status;
        decimal? approved = null;
        int score;
        ScoreBand band;
        var eligibility = EligibilityResult.Eligible;
        string remarks;

        if (queued)
        {
            status = Rng.NextDouble() < 0.6 ? ClaimStatus.Submitted : ClaimStatus.UnderReview;
            score = Rng.Next(55, 96);
            band = score >= 80 ? ScoreBand.High : ScoreBand.Medium;
            remarks = "";
        }
        else
        {
            var o = Rng.NextDouble();
            if (estimate < 1000 || o < 0.15)
            {
                status = ClaimStatus.Rejected; approved = 0; score = Rng.Next(0, 45);
                band = score == 0 ? ScoreBand.NotEligible : ScoreBand.Low;
                eligibility = score == 0 ? EligibilityResult.NotEligible : EligibilityResult.NeedsReview;
                remarks = _h.Pick(new[] { "Rejected: treatment falls within a waiting period.", "Rejected: documents inconsistent with the bill.",
                                          "Rejected: hospitalisation not medically necessary." });
            }
            else if (o < 0.35)
            {
                status = ClaimStatus.PartiallyApproved; approved = decimal.Round(estimate * (decimal)(0.6 + Rng.NextDouble() * 0.3), 0);
                score = Rng.Next(55, 86); band = score >= 80 ? ScoreBand.High : ScoreBand.Medium;
                remarks = "Partially approved: some items not supported by documents.";
            }
            else
            {
                status = ClaimStatus.Approved; approved = decimal.Round(estimate, 0);
                score = Rng.Next(78, 96); band = score >= 80 ? ScoreBand.High : ScoreBand.Medium;
                remarks = "Approved as assessed.";
            }
            if (created.AddDays(3) > DateTime.Now) return false;
        }

        if (approved.HasValue) remainingSi[row] -= approved.Value;

        var claim = new Claim
        {
            ClaimNumber = ReferenceNumbers.Claim(admissionDay, Rng),
            Policy = row, Member = member, Hospital = hospital, Disease = disease, ClaimType = type,
            AdmissionDate = admission, DischargeDate = discharge,
            EnteredBillTotal = total, EnteredReceiptsTotal = total, ClaimedAmount = total,
            EligibilityResult = eligibility, LikelihoodScore = score, ScoreBand = band,
            EstimatedPayable = estimate, CustomerPays = Math.Max(0, total - estimate), ApprovedAmount = approved,
            Status = status, AssignedOfficerId = status == ClaimStatus.Submitted ? null : officer.Id,
            CreatedOn = created, LastAssessedOn = created.AddMinutes(30), SubmittedOn = created.AddHours(2)
        };
        foreach (var i in items) claim.BillItems.Add(i);
        claim.RuleResults.Add(new RuleEvaluationResult
        {
            Claim = claim, RuleName = "History.Imported", Passed = true, Severity = RuleSeverity.Info, ScoreImpact = 0,
            Message = "Synthetic historical claim; detailed rule results were not recorded.", EvaluatedOn = created.AddMinutes(30)
        });
        DemoPersonaSeeder.AddHistory(claim, customer.UserId, officer.Id, created, status, approved, remarks);
        _h.Db.Claims.Add(claim);
        return true;
    }

    private decimal Money(int min, int max) => Rng.Next(min / 100, max / 100) * 100m;

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
}
