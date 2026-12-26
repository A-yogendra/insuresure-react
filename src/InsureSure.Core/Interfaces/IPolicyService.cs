using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Policies;

namespace InsureSure.Core.Interfaces;

public record NewMemberInput(string FullName, DateOnly DateOfBirth, Gender Gender, Relationship Relationship, IReadOnlyList<int> DiseaseIds);

public record RenewalPreview(Policy OldPolicy, RenewalTerms Terms, IReadOnlyList<PolicyMember> CarriedMembers, PremiumQuote Quote);

public class PolicyValidationException : Exception
{
    public IReadOnlyList<string> Errors { get; }
    public PolicyValidationException(IEnumerable<string> errors) : base(string.Join(" ", errors)) => Errors = errors.ToList();
    public PolicyValidationException(string error) : this(new[] { error }) { }
}

public interface IPolicyService
{
    /// <summary>Lazy status maintenance: Active rows past EndDate become Expired; unpaid rows past StartDate + grace become Lapsed.</summary>
    Task RefreshStatusesAsync(int? customerId = null);

    Task<PremiumQuote> QuoteAsync(int planId, decimal sumInsured, IReadOnlyList<NewMemberInput> members);

    Task<Policy> CreatePendingPolicyAsync(int customerId, int planId, decimal sumInsured, IReadOnlyList<NewMemberInput> members);

    Task<RenewalPreview> PreviewRenewalAsync(int policyId, int customerId, IReadOnlyList<NewMemberInput> addedMembers);

    Task<Policy> CreateRenewalAsync(int policyId, int customerId, IReadOnlyList<NewMemberInput> addedMembers);

    Task<Policy> PayAsync(int policyId, int customerId, PaymentMode mode);

    /// <summary>SumInsured − SUM(ApprovedAmount) of Approved / PartiallyApproved claims on that policy row.</summary>
    Task<decimal> GetRemainingSumInsuredAsync(int policyId, int? excludeClaimId = null);
}

public interface IRuleSettingsProvider
{
    Task<Rules.RuleSettingsSnapshot> GetAsync();
}
