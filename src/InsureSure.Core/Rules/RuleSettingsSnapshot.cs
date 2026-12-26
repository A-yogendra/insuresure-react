using System.Globalization;

namespace InsureSure.Core.Rules;

/// <summary>
/// Typed, read-only view over the RuleSettings table. Every business number used by the engines
/// is read from here; a missing key is a configuration error and throws.
/// </summary>
public sealed class RuleSettingsSnapshot
{
    private readonly IReadOnlyDictionary<string, string> _values;

    public RuleSettingsSnapshot(IReadOnlyDictionary<string, string> values)
    {
        _values = new Dictionary<string, string>(values, StringComparer.OrdinalIgnoreCase);
    }

    public string Raw(string key) =>
        _values.TryGetValue(key, out var v) ? v : throw new KeyNotFoundException($"RuleSettings is missing the key '{key}'.");

    public int Int(string key) => int.Parse(Raw(key), NumberStyles.Integer, CultureInfo.InvariantCulture);
    public decimal Decimal(string key) => decimal.Parse(Raw(key), NumberStyles.Number, CultureInfo.InvariantCulture);
    public bool Bool(string key) => bool.Parse(Raw(key));
    public bool Has(string key) => _values.ContainsKey(key);

    public int RenewalGraceDays => Int(RuleSettingKeys.RenewalGraceDays);
    public int SubmissionDeadlineDays => Int(RuleSettingKeys.SubmissionDeadlineDays);
    public int MoratoriumYears => Int(RuleSettingKeys.MoratoriumYears);
    public int PostDischargeBillDays => Int(RuleSettingKeys.PostDischargeBillDays);
    public int PedReviewWindowMonths => Int(RuleSettingKeys.PedReviewWindowMonths);

    public bool ImageChecksEnabled => Bool(RuleSettingKeys.ImageChecksEnabled);
    public double BlurThreshold => (double)Decimal(RuleSettingKeys.BlurThreshold);
    public double MinBrightness => (double)Decimal(RuleSettingKeys.MinBrightness);
    public double MaxBrightness => (double)Decimal(RuleSettingKeys.MaxBrightness);
    public int MinWidth => Int(RuleSettingKeys.MinWidth);
    public int MinHeight => Int(RuleSettingKeys.MinHeight);
    public int MaxFileSizeMB => Int(RuleSettingKeys.MaxFileSizeMB);

    public int MaxScore => Int(RuleSettingKeys.MaxScore);
    public int HighScoreMin => Int(RuleSettingKeys.HighScoreMin);
    public int MediumScoreMin => Int(RuleSettingKeys.MediumScoreMin);
    public decimal AmountTolerance => Decimal(RuleSettingKeys.AmountTolerance);

    public int MissingDocPenalty => Int(RuleSettingKeys.MissingDocPenalty);
    public int PoorQualityPenalty => Int(RuleSettingKeys.PoorQualityPenalty);
    public int ConsistencyPenalty => Int(RuleSettingKeys.ConsistencyPenalty);
    public int LateSubmissionPenalty => Int(RuleSettingKeys.LateSubmissionPenalty);
    public int ExceedsSiPenalty => Int(RuleSettingKeys.ExceedsSiPenalty);
    public int AccidentCodePenalty => Int(RuleSettingKeys.AccidentCodePenalty);
    public int PedRecentClaimPenalty => Int(RuleSettingKeys.PedRecentClaimPenalty);

    public int FloaterMaxAdults => Int(RuleSettingKeys.FloaterMaxAdults);
    public int FloaterMaxChildren => Int(RuleSettingKeys.FloaterMaxChildren);
}
