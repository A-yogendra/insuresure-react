using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Core.Policies;
using InsureSure.Infrastructure.Data;
using InsureSure.Infrastructure.Seed;
using InsureSure.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Tests;

public class RenewalCalculatorTests
{
    private static readonly DateOnly OldEnd = new(2026, 12, 31);
    private static readonly DateOnly First = new(2022, 1, 1);

    [Fact]
    public void Early_renewal_starts_the_day_after_the_old_end_date()
    {
        var t = RenewalCalculator.Compute(OldEnd, First, new DateOnly(2026, 12, 1), 30);
        Assert.True(t.IsEarly);
        Assert.Equal(new DateOnly(2027, 1, 1), t.StartDate);
        Assert.Equal(new DateOnly(2027, 12, 31), t.EndDate);
        Assert.Equal(First, t.FirstInceptionDate);
    }

    [Fact]
    public void Renewal_within_grace_keeps_first_inception()
    {
        var t = RenewalCalculator.Compute(OldEnd, First, OldEnd.AddDays(30), 30);
        Assert.True(t.IsContinuous);
        Assert.Equal(First, t.FirstInceptionDate);
        Assert.Equal(new DateOnly(2023, 5, 5), RenewalCalculator.ClonedJoinedDate(new DateOnly(2023, 5, 5), t));
    }

    [Fact]
    public void Renewal_after_grace_resets_first_inception_and_joined_dates()
    {
        var renewal = OldEnd.AddDays(31);
        var t = RenewalCalculator.Compute(OldEnd, First, renewal, 30);
        Assert.False(t.IsContinuous);
        Assert.Equal(renewal, t.StartDate);
        Assert.Equal(renewal, t.FirstInceptionDate);
        Assert.Equal(renewal, RenewalCalculator.ClonedJoinedDate(new DateOnly(2023, 5, 5), t));
    }
}

public class PremiumCalculatorTests
{
    private static readonly DateOnly On = new(2026, 12, 25);
    private static InsurancePlan FamilyShield => ReferenceData.Plans().Single(p => p.PlanName == ReferenceData.FamilyShield);

    private static List<PlanPremiumRate> Rates(InsurancePlan plan) => ReferenceData.PremiumRates(new[] { plan }).ToList();

    [Fact]
    public void Floater_premium_loads_extra_adults_and_children_on_the_eldest_band()
    {
        var plan = FamilyShield;
        var members = new List<QuoteMember>
        {
            new("Member", new DateOnly(1986, 3, 1), Relationship.Self),     // 40 → band 36–45
            new("Member", new DateOnly(1990, 3, 1), Relationship.Spouse),
            new("Member", new DateOnly(2018, 3, 1), Relationship.Son),
        };
        var rates = Rates(plan);
        var q = PremiumCalculator.Quote(plan, rates, 500000m, members, On, 2, 3);
        Assert.True(q.IsValid);
        Assert.Equal(40, q.RatedAge);
        Assert.Equal(1.55m, q.LoadFactor); // 1 + 0.35×1 + 0.20×1
        var baseRate = rates.Single(r => r.AgeFrom == 36 && r.SumInsured == 500000m).AnnualPremium;
        Assert.Equal(Math.Round(baseRate * 1.55m, 0, MidpointRounding.AwayFromZero), q.AnnualPremium);
    }

    [Fact]
    public void Floater_requires_an_adult_aged_18_or_over()
    {
        var q = PremiumCalculator.Quote(FamilyShield, Rates(FamilyShield), 500000m,
            new List<QuoteMember> { new("Member", new DateOnly(2015, 1, 1), Relationship.Son) }, On, 2, 3);
        Assert.False(q.IsValid);
        Assert.Contains(q.Errors, e => e.Contains("at least one adult aged 18 or over"));
    }

    [Fact]
    public void Entry_age_is_enforced()
    {
        var senior = ReferenceData.Plans().Single(p => p.PlanName == ReferenceData.SeniorSecure);
        var q = PremiumCalculator.Quote(senior, Rates(senior), 500000m, new List<QuoteMember> { new("Member", new DateOnly(1990, 1, 1), Relationship.Self) }, On, 2, 3);
        Assert.False(q.IsValid);
    }
}

/// <summary>PolicyService against EF InMemory: early renewal clones members and conditions; payment activates.</summary>
public class PolicyServiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 25);

    private static async Task<(AppDbContext Db, PolicyService Svc, Policy Old)> SetupAsync(DateOnly oldStart)
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.RuleSettings.AddRange(ReferenceData.RuleSettings());
        var plan = ReferenceData.Plans().Single(p => p.PlanName == ReferenceData.FamilyShield);
        db.InsurancePlans.Add(plan);
        await db.SaveChangesAsync();
        db.PlanPremiumRates.AddRange(ReferenceData.PremiumRates(new[] { plan }));
        var diabetes = new Disease { Name = "Type 2 diabetes mellitus", Icd10Code = "E11", Category = "Endocrine" };
        db.Diseases.Add(diabetes);
        var customer = new Customer { UserId = "u1", FullName = "Test Customer", DateOfBirth = new DateOnly(1985, 1, 1), Gender = Gender.Male, Phone = "9000000000", Email = "t@example.com", AddressLine = "1 Street", City = "Pune", CreatedOn = DateTime.Now };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        var old = new Policy
        {
            PolicyNumber = "POL-OLD", CustomerId = customer.CustomerId, PlanId = plan.PlanId, SumInsured = 500000m, FirstInceptionDate = oldStart.AddYears(-2),
            StartDate = oldStart, EndDate = RenewalCalculator.EndFor(oldStart), PremiumAmount = 10000m, Status = PolicyStatus.Active
        };
        var self = new PolicyMember { FullName = "Arjun Rao", DateOfBirth = new DateOnly(1985, 1, 1), Gender = Gender.Male, Relationship = Relationship.Self, JoinedDate = oldStart.AddYears(-2) };
        self.Conditions.Add(new MemberCondition { Disease = diabetes, DeclaredOn = oldStart.AddYears(-2) });
        var spouse = new PolicyMember { FullName = "Meera Rao", DateOfBirth = new DateOnly(1988, 1, 1), Gender = Gender.Female, Relationship = Relationship.Spouse, JoinedDate = oldStart.AddYears(-1) };
        old.Members.Add(self);
        old.Members.Add(spouse);
        db.Policies.Add(old);
        await db.SaveChangesAsync();

        var svc = new PolicyService(db, new RuleSettingsProvider(db), () => Today);
        return (db, svc, old);
    }

    [Fact]
    public async Task Early_renewal_clones_members_and_conditions_and_does_not_overlap()
    {
        var (db, svc, old) = await SetupAsync(Today.AddMonths(-11)); // ends in about a month
        var added = new List<NewMemberInput> { new("Kiran Rao", new DateOnly(2016, 6, 1), Gender.Male, Relationship.Son, Array.Empty<int>()) };

        var renewed = await svc.CreateRenewalAsync(old.PolicyId, old.CustomerId, added);
        Assert.Equal(PolicyStatus.PendingPayment, renewed.Status);
        Assert.Equal(old.EndDate.AddDays(1), renewed.StartDate);
        Assert.Equal(old.PolicyId, renewed.PreviousPolicyId);

        renewed = await svc.PayAsync(renewed.PolicyId, old.CustomerId, PaymentMode.UPI);
        var members = await db.PolicyMembers.Include(m => m.Conditions).Where(m => m.PolicyId == renewed.PolicyId).ToListAsync();

        Assert.Equal(old.FirstInceptionDate, renewed.FirstInceptionDate);
        Assert.Equal(old.EndDate.AddDays(1), renewed.StartDate);
        Assert.Equal(3, members.Count);
        var self = members.Single(m => m.Relationship == Relationship.Self);
        Assert.Equal(old.Members.Single(m => m.Relationship == Relationship.Self).JoinedDate, self.JoinedDate);
        Assert.Single(self.Conditions);
        Assert.Equal(Today.AddMonths(-11).AddYears(-2), self.Conditions.Single().DeclaredOn);
        Assert.Equal(renewed.StartDate, members.Single(m => m.Relationship == Relationship.Son).JoinedDate);
        Assert.True(await db.PremiumPayments.AnyAsync(p => p.PolicyId == renewed.PolicyId && p.Status == PaymentStatus.Success));
    }

    [Fact]
    public async Task A_policy_cannot_be_renewed_twice()
    {
        var (_, svc, old) = await SetupAsync(Today.AddMonths(-11));
        await svc.CreateRenewalAsync(old.PolicyId, old.CustomerId, Array.Empty<NewMemberInput>());
        await Assert.ThrowsAnyAsync<Exception>(() => svc.CreateRenewalAsync(old.PolicyId, old.CustomerId, Array.Empty<NewMemberInput>()));
    }

    [Fact]
    public async Task Renewal_after_grace_period_resets_first_inception_and_joined_dates()
    {
        var (db, svc, old) = await SetupAsync(Today.AddYears(-1).AddDays(-40)); // ended ~40 days ago
        await svc.RefreshStatusesAsync(old.CustomerId);
        Assert.Equal(PolicyStatus.Expired, (await db.Policies.FindAsync(old.PolicyId))!.Status);

        var renewed = await svc.CreateRenewalAsync(old.PolicyId, old.CustomerId, Array.Empty<NewMemberInput>());
        renewed = await svc.PayAsync(renewed.PolicyId, old.CustomerId, PaymentMode.Card);

        Assert.Equal(Today, renewed.StartDate);
        Assert.Equal(Today, renewed.FirstInceptionDate);
        var members = await db.PolicyMembers.Include(m => m.Conditions).Where(m => m.PolicyId == renewed.PolicyId).ToListAsync();
        Assert.All(members, m => Assert.Equal(Today, m.JoinedDate));
        Assert.Single(members.Single(m => m.Relationship == Relationship.Self).Conditions); // conditions still cloned
    }

    [Fact]
    public async Task Remaining_sum_insured_subtracts_only_approved_claims_on_that_row()
    {
        var (db, svc, old) = await SetupAsync(Today.AddMonths(-6));
        var hospital = new Hospital { Name = "H", City = "Pune", StandardRoomRate = 4000m };
        db.Hospitals.Add(hospital);
        await db.SaveChangesAsync();
        Claim NewClaim(ClaimStatus s, decimal? approved) => new()
        {
            ClaimNumber = Guid.NewGuid().ToString("N")[..12], PolicyId = old.PolicyId, MemberId = old.Members.First().MemberId, HospitalId = hospital.HospitalId,
            DiseaseId = db.Diseases.First().DiseaseId, ClaimType = ClaimType.Illness, AdmissionDate = DateTime.Today.AddDays(-30), DischargeDate = DateTime.Today.AddDays(-27),
            Status = s, ApprovedAmount = approved, CreatedOn = DateTime.Now
        };
        db.Claims.AddRange(NewClaim(ClaimStatus.Approved, 100000m), NewClaim(ClaimStatus.PartiallyApproved, 50000m), NewClaim(ClaimStatus.Rejected, null), NewClaim(ClaimStatus.Submitted, null));
        await db.SaveChangesAsync();
        Assert.Equal(350000m, await svc.GetRemainingSumInsuredAsync(old.PolicyId));
    }
}
