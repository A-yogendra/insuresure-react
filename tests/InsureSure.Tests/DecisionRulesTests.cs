using InsureSure.Core.Enums;
using InsureSure.Core.Rules;

namespace InsureSure.Tests;

/// <summary>Milestone 8 – officer decision validation.</summary>
public class DecisionRulesTests
{
    [Theory]
    [InlineData(ClaimStatus.Submitted, ClaimStatus.Approved, 91125, "Matches estimate", true)]
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.PartiallyApproved, 50000, "Partial – room rent", true)]
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.Rejected, null, "Excluded condition", true)]
    [InlineData(ClaimStatus.Ready, ClaimStatus.Approved, 1000, "Not submitted yet", false)]           // not reviewable
    [InlineData(ClaimStatus.Approved, ClaimStatus.Rejected, null, "Already decided", false)]          // final
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.Approved, 0, "Zero amount", false)]
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.Approved, 600000, "Above remaining SI", false)]
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.Approved, 160000, "Above claimed", false)]
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.PartiallyApproved, 150000, "Full amount", false)] // partial must be < claimed
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.Rejected, 5000, "Amount on reject", false)]
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.Approved, 1000, "", false)]                       // remarks required
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.UnderReview, null, "Not a decision", false)]
    public void Validates_decisions(ClaimStatus current, ClaimStatus decision, int? amount, string remarks, bool valid)
    {
        var errors = DecisionRules.Validate(current, decision, amount.HasValue ? (decimal?)amount.Value : null, remarks, claimedAmount: 150000m, remainingSumInsured: 500000m);
        Assert.Equal(valid, errors.Count == 0);
    }
}
