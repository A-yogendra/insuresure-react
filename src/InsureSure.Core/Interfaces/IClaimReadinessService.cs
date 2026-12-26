namespace InsureSure.Core.Interfaces;

public class ClaimActionException : Exception
{
    public ClaimActionException(string message) : base(message) { }
}

/// <summary>Loads a claim, runs <see cref="IClaimAssessmentService"/> and persists the results (rule results, line payables, score, status).</summary>
public interface IClaimReadinessService
{
    Task<ClaimAssessment> CheckReadinessAsync(int claimId, string userId);

    /// <summary>Customer submits a Ready claim → Submitted.</summary>
    Task SubmitAsync(int claimId, string userId);
}
