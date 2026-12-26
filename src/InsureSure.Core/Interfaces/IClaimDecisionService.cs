using InsureSure.Core.Enums;

namespace InsureSure.Core.Interfaces;

public class DecisionValidationException : Exception
{
    public IReadOnlyList<string> Errors { get; }
    public DecisionValidationException(IReadOnlyList<string> errors) : base(string.Join(" ", errors)) => Errors = errors;
}

/// <summary>Section 8 – officer workflow. Every status change is written to ClaimStatusHistory.</summary>
public interface IClaimDecisionService
{
    /// <summary>Officer opens a claim: Submitted → UnderReview.</summary>
    Task OpenAsync(int claimId, string officerId);
    Task AssignToSelfAsync(int claimId, string officerId);
    Task DecideAsync(int claimId, string officerId, ClaimStatus decision, decimal? approvedAmount, string remarks);
}
