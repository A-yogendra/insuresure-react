using InsureSure.Core.Entities;

namespace InsureSure.Core.Rules;

/// <summary>
/// Everything the engines need to assess one claim, loaded up-front so the engines are pure functions.
/// Navigation properties used: Claim.BillItems[].Category, Member.Conditions, CustomerPolicies[].Members, Documents[].DocumentType.
/// </summary>
public sealed class ClaimAssessmentContext
{
    /// <summary>The moment of the assessment ("today" for the late-submission rule).</summary>
    public required DateTime Now { get; init; }
    public required RuleSettingsSnapshot Settings { get; init; }

    public required Claim Claim { get; init; }
    public required PolicyMember Member { get; init; }
    public required Disease Disease { get; init; }
    public required InsurancePlan Plan { get; init; }

    /// <summary>The policy row the claim is linked to (used for SI when no covering row is found).</summary>
    public required Policy ClaimPolicy { get; init; }

    /// <summary>All policy-year rows of the customer (any status), with Members loaded.</summary>
    public required IReadOnlyList<Policy> CustomerPolicies { get; init; }

    /// <summary>SUM(ApprovedAmount) of Approved / PartiallyApproved claims per policy row, excluding this claim.</summary>
    public required IReadOnlyDictionary<int, decimal> ApprovedTotalsByPolicy { get; init; }

    public PlanDiseaseRule? PlanDiseaseRule { get; init; }
    public PermanentExclusion? Exclusion { get; init; }

    public required IReadOnlyList<ClaimChecklistItem> Checklist { get; init; }
    public required IReadOnlyList<ClaimDocument> Documents { get; init; }
}

/// <summary>Result of the Section 7.1 policy lookup.</summary>
public sealed record PolicyVerification(Policy? CoveringPolicy, bool MemberCovered, decimal? RemainingSumInsured);

public sealed record EligibilityEvaluation(IReadOnlyList<RuleResult> Results, PolicyVerification Verification);
