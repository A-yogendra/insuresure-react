using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Core.Policies;
using InsureSure.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Infrastructure.Services;

public class PolicyService : IPolicyService
{
    private readonly AppDbContext _db;
    private readonly IRuleSettingsProvider _settings;
    private readonly Func<DateOnly> _today;
    private readonly Random _rng = new();

    public PolicyService(AppDbContext db, IRuleSettingsProvider settings) : this(db, settings, () => DateOnly.FromDateTime(DateTime.Today)) { }

    /// <summary>Test constructor with an injectable clock.</summary>
    public PolicyService(AppDbContext db, IRuleSettingsProvider settings, Func<DateOnly> today)
    {
        _db = db;
        _settings = settings;
        _today = today;
    }

    public async Task RefreshStatusesAsync(int? customerId = null)
    {
        var today = _today();
        var grace = (await _settings.GetAsync()).RenewalGraceDays;
        var lapseBefore = today.AddDays(-grace);

        var query = _db.Policies.Where(p =>
            (p.Status == PolicyStatus.Active && p.EndDate < today) ||
            (p.Status == PolicyStatus.PendingPayment && p.StartDate < lapseBefore));
        if (customerId.HasValue) query = query.Where(p => p.CustomerId == customerId.Value);

        var stale = await query.ToListAsync();
        foreach (var p in stale)
        {
            p.Status = p.Status == PolicyStatus.Active ? PolicyStatus.Expired : PolicyStatus.Lapsed;
        }
        if (stale.Count > 0) await _db.SaveChangesAsync();
    }

    public async Task<PremiumQuote> QuoteAsync(int planId, decimal sumInsured, IReadOnlyList<NewMemberInput> members)
    {
        var plan = await _db.InsurancePlans.AsNoTracking().FirstOrDefaultAsync(p => p.PlanId == planId && p.IsActive)
                   ?? throw new PolicyValidationException("The selected plan is not available.");
        var rates = await _db.PlanPremiumRates.AsNoTracking().Where(r => r.PlanId == planId).ToListAsync();
        var s = await _settings.GetAsync();
        return PremiumCalculator.Quote(plan, rates, sumInsured, ToQuoteMembers(members), _today(), s.FloaterMaxAdults, s.FloaterMaxChildren);
    }

    public async Task<Policy> CreatePendingPolicyAsync(int customerId, int planId, decimal sumInsured, IReadOnlyList<NewMemberInput> members)
    {
        var quote = await QuoteAsync(planId, sumInsured, members);
        if (!quote.IsValid) throw new PolicyValidationException(quote.Errors);
        await EnsureDiseasesExistAsync(members);

        var today = _today();
        var policy = new Policy
        {
            PolicyNumber = ReferenceNumbers.Policy(today, _rng),
            CustomerId = customerId,
            PlanId = planId,
            SumInsured = sumInsured,
            // Provisional dates; they are fixed when the premium is paid (StartDate = payment date).
            FirstInceptionDate = today,
            StartDate = today,
            EndDate = RenewalCalculator.EndFor(today),
            PremiumAmount = quote.AnnualPremium,
            Status = PolicyStatus.PendingPayment
        };
        foreach (var m in members) policy.Members.Add(NewMember(m, today));

        _db.Policies.Add(policy);
        await _db.SaveChangesAsync();
        return policy;
    }

    public async Task<RenewalPreview> PreviewRenewalAsync(int policyId, int customerId, IReadOnlyList<NewMemberInput> addedMembers)
    {
        var old = await LoadRenewableAsync(policyId, customerId);
        var s = await _settings.GetAsync();
        var terms = RenewalCalculator.Compute(old.EndDate, old.FirstInceptionDate, _today(), s.RenewalGraceDays);

        var plan = old.Plan!;
        var rates = await _db.PlanPremiumRates.AsNoTracking().Where(r => r.PlanId == plan.PlanId).ToListAsync();

        // Existing members renew regardless of entry age; newly added members must meet the plan's entry ages.
        var addErrors = addedMembers.Count == 0 ? new List<string>() :
            PremiumCalculator.ValidateMembers(plan, ToQuoteMembers(addedMembers), terms.StartDate, int.MaxValue, int.MaxValue)
                .Where(e => !e.StartsWith("A floater policy must include", StringComparison.Ordinal) && !e.StartsWith("An individual plan", StringComparison.Ordinal))
                .ToList();
        var all = old.Members.Select(m => new QuoteMember(m.FullName, m.DateOfBirth, m.Relationship)).Concat(ToQuoteMembers(addedMembers)).ToList();
        var quote = PremiumCalculator.Quote(plan, rates, old.SumInsured, all, terms.StartDate, s.FloaterMaxAdults, s.FloaterMaxChildren, checkEntryAge: false);
        if (addErrors.Count > 0) quote = quote with { Errors = quote.Errors.Concat(addErrors).ToList() };

        return new RenewalPreview(old, terms, old.Members.ToList(), quote);
    }

    public async Task<Policy> CreateRenewalAsync(int policyId, int customerId, IReadOnlyList<NewMemberInput> addedMembers)
    {
        var preview = await PreviewRenewalAsync(policyId, customerId, addedMembers);
        if (!preview.Quote.IsValid) throw new PolicyValidationException(preview.Quote.Errors);
        await EnsureDiseasesExistAsync(addedMembers);

        var old = preview.OldPolicy;
        var terms = preview.Terms;
        var renewal = new Policy
        {
            PolicyNumber = ReferenceNumbers.Policy(terms.StartDate, _rng),
            CustomerId = old.CustomerId,
            PlanId = old.PlanId,
            PreviousPolicyId = old.PolicyId,
            SumInsured = old.SumInsured,
            FirstInceptionDate = terms.FirstInceptionDate,
            StartDate = terms.StartDate,
            EndDate = terms.EndDate,
            PremiumAmount = preview.Quote.AnnualPremium,
            Status = PolicyStatus.PendingPayment
        };

        // Clone every member and its declared conditions onto the new policy-year row.
        foreach (var m in old.Members)
        {
            var clone = new PolicyMember
            {
                FullName = m.FullName, DateOfBirth = m.DateOfBirth, Gender = m.Gender, Relationship = m.Relationship,
                JoinedDate = RenewalCalculator.ClonedJoinedDate(m.JoinedDate, terms)
            };
            foreach (var c in m.Conditions)
            {
                clone.Conditions.Add(new MemberCondition { DiseaseId = c.DiseaseId, DeclaredOn = terms.IsContinuous ? c.DeclaredOn : terms.StartDate });
            }
            renewal.Members.Add(clone);
        }

        // Members added at renewal are first covered from the new StartDate.
        foreach (var m in addedMembers) renewal.Members.Add(NewMember(m, terms.StartDate));

        _db.Policies.Add(renewal);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new PolicyValidationException("This policy has already been renewed.");
        }
        return renewal;
    }

    public async Task<Policy> PayAsync(int policyId, int customerId, PaymentMode mode)
    {
        await RefreshStatusesAsync(customerId);
        var policy = await _db.Policies
            .Include(p => p.Members).ThenInclude(m => m.Conditions)
            .Include(p => p.PreviousPolicy).ThenInclude(p => p!.Members)
            .FirstOrDefaultAsync(p => p.PolicyId == policyId && p.CustomerId == customerId)
            ?? throw new PolicyValidationException("Policy not found.");
        if (policy.Status != PolicyStatus.PendingPayment)
            throw new PolicyValidationException(policy.Status == PolicyStatus.Lapsed
                ? "This offer has lapsed because it was not paid in time. Please start a new purchase."
                : "This policy is not awaiting payment.");

        var today = _today();
        if (policy.PreviousPolicy == null)
        {
            // New purchase: cover starts on the payment date.
            policy.StartDate = today;
            policy.EndDate = RenewalCalculator.EndFor(today);
            policy.FirstInceptionDate = today;
            foreach (var m in policy.Members)
            {
                m.JoinedDate = today;
                foreach (var c in m.Conditions) c.DeclaredOn = today;
            }
        }
        else
        {
            // Renewal: re-evaluate continuity on the actual payment date.
            var old = policy.PreviousPolicy;
            var grace = (await _settings.GetAsync()).RenewalGraceDays;
            var terms = RenewalCalculator.Compute(old.EndDate, old.FirstInceptionDate, today, grace);
            policy.StartDate = terms.StartDate;
            policy.EndDate = terms.EndDate;
            policy.FirstInceptionDate = terms.FirstInceptionDate;
            foreach (var m in policy.Members)
            {
                var previous = old.Members.FirstOrDefault(o => o.FullName == m.FullName && o.DateOfBirth == m.DateOfBirth);
                m.JoinedDate = previous != null && terms.IsContinuous ? previous.JoinedDate : terms.StartDate;
                if (!terms.IsContinuous) foreach (var c in m.Conditions) c.DeclaredOn = terms.StartDate;
            }
        }

        // Paid: the row is Active (cover runs from StartDate; an early renewal starts the day after the old EndDate).
        policy.Status = PolicyStatus.Active;
        policy.Payments.Add(new PremiumPayment
        {
            Amount = policy.PremiumAmount, PaidOn = DateTime.Now, Mode = mode, Status = PaymentStatus.Success,
            TransactionRef = ReferenceNumbers.Transaction(_rng)
        });
        await _db.SaveChangesAsync();
        return policy;
    }

    public async Task<decimal> GetRemainingSumInsuredAsync(int policyId, int? excludeClaimId = null)
    {
        var si = await _db.Policies.Where(p => p.PolicyId == policyId).Select(p => p.SumInsured).FirstAsync();
        var used = await _db.Claims
            .Where(c => c.PolicyId == policyId && c.ClaimId != (excludeClaimId ?? 0) &&
                        (c.Status == ClaimStatus.Approved || c.Status == ClaimStatus.PartiallyApproved))
            .SumAsync(c => c.ApprovedAmount ?? 0m);
        return Math.Max(0m, si - used);
    }

    // ---------------- helpers ----------------
    private async Task<Policy> LoadRenewableAsync(int policyId, int customerId)
    {
        await RefreshStatusesAsync(customerId);
        var old = await _db.Policies
            .Include(p => p.Plan)
            .Include(p => p.Members).ThenInclude(m => m.Conditions)
            .FirstOrDefaultAsync(p => p.PolicyId == policyId && p.CustomerId == customerId)
            ?? throw new PolicyValidationException("Policy not found.");
        if (old.Status is not (PolicyStatus.Active or PolicyStatus.Expired))
            throw new PolicyValidationException("Only an active or expired (paid) policy can be renewed.");
        if (await _db.Policies.AnyAsync(p => p.PreviousPolicyId == old.PolicyId))
            throw new PolicyValidationException("This policy has already been renewed.");
        if (!old.Plan!.IsActive)
            throw new PolicyValidationException("This plan is no longer offered for renewal.");
        return old;
    }

    private static List<QuoteMember> ToQuoteMembers(IEnumerable<NewMemberInput> members) =>
        members.Select(m => new QuoteMember(m.FullName.Trim(), m.DateOfBirth, m.Relationship)).ToList();

    private static PolicyMember NewMember(NewMemberInput m, DateOnly joined)
    {
        var member = new PolicyMember
        {
            FullName = m.FullName.Trim(), DateOfBirth = m.DateOfBirth, Gender = m.Gender, Relationship = m.Relationship, JoinedDate = joined
        };
        foreach (var diseaseId in m.DiseaseIds.Distinct())
        {
            member.Conditions.Add(new MemberCondition { DiseaseId = diseaseId, DeclaredOn = joined });
        }
        return member;
    }

    private async Task EnsureDiseasesExistAsync(IEnumerable<NewMemberInput> members)
    {
        var ids = members.SelectMany(m => m.DiseaseIds).Distinct().ToList();
        if (ids.Count == 0) return;
        var found = await _db.Diseases.CountAsync(d => ids.Contains(d.DiseaseId));
        if (found != ids.Count) throw new PolicyValidationException("One or more declared conditions are not recognised.");
    }
}
