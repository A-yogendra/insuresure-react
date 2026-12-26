using System.ComponentModel.DataAnnotations;
using InsureSure.Core.Enums;

namespace InsureSure.Core.Entities;

public class InsurancePlan : IValidatableObject
{
    public int PlanId { get; set; }

    [Required, MaxLength(100), Display(Name = "Plan name")]
    public string PlanName { get; set; } = string.Empty;

    [Display(Name = "Plan type")]
    public PlanType PlanType { get; set; }

    [Range(0, 100), Display(Name = "Min entry age")]
    public int MinEntryAge { get; set; }

    [Range(0, 100), Display(Name = "Max entry age")]
    public int MaxEntryAge { get; set; }

    [Range(typeof(decimal), "0", "100"), Display(Name = "Room rent % of SI per day")]
    public decimal RoomRentPercent { get; set; }

    [Range(typeof(decimal), "0", "100"), Display(Name = "ICU rent % of SI per day")]
    public decimal IcuRentPercent { get; set; }

    [Range(typeof(decimal), "0", "100"), Display(Name = "Co-pay %")]
    public decimal CoPayPercent { get; set; }

    [Range(typeof(decimal), "0", "100000000"), Display(Name = "Deductible (₹)")]
    public decimal Deductible { get; set; }

    [Range(0, 365), Display(Name = "Initial waiting (days)")]
    public int InitialWaitingDays { get; set; }

    [Range(0, 36), Display(Name = "Pre-existing disease waiting (months)")]
    public int PedWaitingMonths { get; set; }

    [Range(0, 36), Display(Name = "Default specific-disease waiting (months)")]
    public int DefaultSpecificWaitingMonths { get; set; }

    [Range(typeof(decimal), "0", "100"), Display(Name = "Floater load per extra adult %")]
    public decimal FloaterAdultLoadPercent { get; set; }

    [Range(typeof(decimal), "0", "100"), Display(Name = "Floater load per child %")]
    public decimal FloaterChildLoadPercent { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; }

    public ICollection<PlanPremiumRate> PremiumRates { get; set; } = new List<PlanPremiumRate>();
    public ICollection<PlanDiseaseRule> DiseaseRules { get; set; } = new List<PlanDiseaseRule>();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (MinEntryAge > MaxEntryAge)
        {
            yield return new ValidationResult("Min entry age must be less than or equal to max entry age.",
                new[] { nameof(MinEntryAge), nameof(MaxEntryAge) });
        }
    }
}
