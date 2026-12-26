using InsureSure.Core.Entities;
using InsureSure.Core.Enums;

namespace InsureSure.Core.Interfaces;

public static class ClaimStates
{
    /// <summary>States in which the customer may still edit the claim.</summary>
    public static bool IsEditable(ClaimStatus s) => s is ClaimStatus.Draft or ClaimStatus.ActionRequired or ClaimStatus.Ready or ClaimStatus.NotEligible;

    public static bool IsFinal(ClaimStatus s) => s is ClaimStatus.Approved or ClaimStatus.PartiallyApproved or ClaimStatus.Rejected;
}

public interface IClaimWorkflowService
{
    /// <summary>Changes the status and writes a ClaimStatusHistory row (no-op if unchanged). Does not save.</summary>
    void ChangeStatus(Claim claim, ClaimStatus newStatus, string userId, string? remarks);

    /// <summary>
    /// Finds the policy-year row (Active or Expired, StartDate ≤ admission ≤ EndDate) of this customer that covers the same person
    /// as <paramref name="member"/> (matched by name and date of birth). Returns null when none covers the admission date.
    /// </summary>
    Task<(Policy Policy, PolicyMember Member)?> ResolveCoveringPolicyAsync(int customerId, PolicyMember member, DateTime admissionDate);

    /// <summary>Called after a customer edits a claim: a previously Ready claim must be re-checked.</summary>
    void MarkChanged(Claim claim, string userId);
}
