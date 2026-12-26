using System.ComponentModel.DataAnnotations;

namespace InsureSure.Core.Entities;

public class PlanPremiumRate : IValidatableObject
{
    [Key]
    public int RateId { get; set; }

    [Display(Name = "Plan")]
    public int PlanId { get; set; }
    public InsurancePlan? Plan { get; set; }

    [Range(0, 100), Display(Name = "Age from")]
    public int AgeFrom { get; set; }

    [Range(0, 100), Display(Name = "Age to")]
    public int AgeTo { get; set; }

    [Range(typeof(decimal), "1", "100000000"), Display(Name = "Sum insured (₹)")]
    public decimal SumInsured { get; set; }

    [Range(typeof(decimal), "0", "100000000"), Display(Name = "Annual premium (₹)")]
    public decimal AnnualPremium { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (AgeFrom > AgeTo)
        {
            yield return new ValidationResult("Age from must be less than or equal to age to.",
                new[] { nameof(AgeFrom), nameof(AgeTo) });
        }
    }
}
