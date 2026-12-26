using System.ComponentModel.DataAnnotations;

namespace InsureSure.Core.Entities;

public class PermanentExclusion
{
    [Key]
    public int ExclusionId { get; set; }

    [Display(Name = "Disease (optional)")]
    public int? DiseaseId { get; set; }
    public Disease? Disease { get; set; }

    [Required, MaxLength(250)]
    public string Description { get; set; } = string.Empty;
}
