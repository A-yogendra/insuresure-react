namespace InsureSure.Core.Rules;

/// <summary>Keys of the RuleSettings table. Values always come from the database.</summary>
public static class RuleSettingKeys
{
    // Periods
    public const string RenewalGraceDays = "RenewalGraceDays";
    public const string SubmissionDeadlineDays = "SubmissionDeadlineDays";
    public const string MoratoriumYears = "MoratoriumYears";
    public const string PostDischargeBillDays = "PostDischargeBillDays";
    public const string PedReviewWindowMonths = "PedReviewWindowMonths";

    // Image checks
    public const string ImageChecksEnabled = "ImageChecksEnabled";
    public const string BlurThreshold = "BlurThreshold";
    public const string MinBrightness = "MinBrightness";
    public const string MaxBrightness = "MaxBrightness";
    public const string MinWidth = "MinWidth";
    public const string MinHeight = "MinHeight";
    public const string MaxFileSizeMB = "MaxFileSizeMB";

    // Score
    public const string MaxScore = "MaxScore";
    public const string HighScoreMin = "HighScoreMin";
    public const string MediumScoreMin = "MediumScoreMin";
    public const string AmountTolerance = "AmountTolerance";

    // Penalties (stored as negative integers)
    public const string MissingDocPenalty = "MissingDocPenalty";
    public const string PoorQualityPenalty = "PoorQualityPenalty";
    public const string ConsistencyPenalty = "ConsistencyPenalty";
    public const string LateSubmissionPenalty = "LateSubmissionPenalty";
    public const string ExceedsSiPenalty = "ExceedsSiPenalty";
    public const string AccidentCodePenalty = "AccidentCodePenalty";
    public const string PedRecentClaimPenalty = "PedRecentClaimPenalty";

    // Policy purchase
    public const string FloaterMaxAdults = "FloaterMaxAdults";
    public const string FloaterMaxChildren = "FloaterMaxChildren";
}
