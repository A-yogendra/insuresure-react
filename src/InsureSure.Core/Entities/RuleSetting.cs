using System.ComponentModel.DataAnnotations;
using System.Globalization;
using InsureSure.Core.Enums;

namespace InsureSure.Core.Entities;

public class RuleSetting : IValidatableObject
{
    [Key, Required, MaxLength(60), Display(Name = "Key")]
    public string SettingKey { get; set; } = string.Empty;

    [Required, MaxLength(100), Display(Name = "Value")]
    public string SettingValue { get; set; } = string.Empty;

    [Display(Name = "Data type")]
    public SettingDataType DataType { get; set; }

    [MaxLength(300)]
    public string? Description { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var ok = DataType switch
        {
            SettingDataType.Int => int.TryParse(SettingValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
            SettingDataType.Decimal => decimal.TryParse(SettingValue, NumberStyles.Number, CultureInfo.InvariantCulture, out _),
            SettingDataType.Bool => bool.TryParse(SettingValue, out _),
            _ => true
        };
        if (!ok)
        {
            yield return new ValidationResult($"Value must be a valid {DataType}.", new[] { nameof(SettingValue) });
        }
    }
}
