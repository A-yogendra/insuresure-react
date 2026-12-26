using InsureSure.Core.Enums;

namespace InsureSure.Core.Rules;

/// <summary>Section 8 – validation of an officer's decision. Pure C#.</summary>
public static class DecisionRules
{
    public static readonly ClaimStatus[] Decisions = { ClaimStatus.Approved, ClaimStatus.PartiallyApproved, ClaimStatus.Rejected };

    public static bool IsReviewable(ClaimStatus s) => s is ClaimStatus.Submitted or ClaimStatus.UnderReview;

    public static List<string> Validate(ClaimStatus current, ClaimStatus decision, decimal? amount, string? remarks, decimal claimedAmount, decimal remainingSumInsured)
    {
        var errors = new List<string>();
        if (!IsReviewable(current)) errors.Add($"A {current} claim cannot be decided; only Submitted or Under Review claims can.");
        if (!Decisions.Contains(decision)) errors.Add("Choose Approve, Partially approve or Reject.");
        if (string.IsNullOrWhiteSpace(remarks) || remarks.Trim().Length < 5) errors.Add("Remarks are required (at least 5 characters).");

        switch (decision)
        {
            case ClaimStatus.Approved:
            case ClaimStatus.PartiallyApproved:
                if (amount is null or <= 0) { errors.Add("Enter an approved amount greater than zero."); break; }
                if (amount > remainingSumInsured) errors.Add($"The approved amount cannot exceed the remaining sum insured (₹{RoomTip.Money(remainingSumInsured)}).");
                if (amount > claimedAmount) errors.Add($"The approved amount cannot exceed the amount claimed (₹{RoomTip.Money(claimedAmount)}).");
                if (decision == ClaimStatus.PartiallyApproved && amount >= claimedAmount) errors.Add("A partial approval must be less than the amount claimed; use Approve for the full amount.");
                break;
            case ClaimStatus.Rejected:
                if (amount is > 0) errors.Add("A rejected claim has no approved amount.");
                break;
        }
        return errors;
    }
}
