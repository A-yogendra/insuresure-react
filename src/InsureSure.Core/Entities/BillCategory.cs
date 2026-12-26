using System.ComponentModel.DataAnnotations;

namespace InsureSure.Core.Entities;

public class BillCategory : IValidatableObject
{
    [Key]
    public int CategoryId { get; set; }

    [Required, MaxLength(60)]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Room rent")]
    public bool IsRoomRent { get; set; }

    [Display(Name = "ICU")]
    public bool IsIcu { get; set; }

    [Display(Name = "Proportionate deduction applies")]
    public bool IsProportionateApplicable { get; set; }

    [Display(Name = "Non-payable")]
    public bool IsNonPayable { get; set; }

    public bool IsRoomOrIcu => IsRoomRent || IsIcu;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (IsRoomRent && IsIcu)
        {
            yield return new ValidationResult("A category cannot be both room rent and ICU.",
                new[] { nameof(IsRoomRent), nameof(IsIcu) });
        }
    }
}
