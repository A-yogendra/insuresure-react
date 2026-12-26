using System.ComponentModel.DataAnnotations;

namespace InsureSure.Core.Entities;

public class Disease
{
    public int DiseaseId { get; set; }

    [Required, MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(10), Display(Name = "ICD-10 code")]
    public string Icd10Code { get; set; } = string.Empty;

    [MaxLength(60)]
    public string? Category { get; set; }

    [Display(Name = "Specific waiting disease")]
    public bool IsSpecificWaitingDisease { get; set; }

    [Display(Name = "Day-care procedure")]
    public bool IsDayCare { get; set; }

    [Display(Name = "Accident / injury code")]
    public bool IsAccidentCode { get; set; }

    public string Display => $"{Name} ({Icd10Code})";
}
