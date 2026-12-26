using System.ComponentModel.DataAnnotations;

namespace InsureSure.Core.Entities;

public class Hospital
{
    public int HospitalId { get; set; }

    [Required, MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string City { get; set; } = string.Empty;

    [Display(Name = "Network hospital")]
    public bool IsNetwork { get; set; }

    [Range(typeof(decimal), "0", "10000000"), Display(Name = "Standard room rate (₹/day)")]
    public decimal StandardRoomRate { get; set; }
}
