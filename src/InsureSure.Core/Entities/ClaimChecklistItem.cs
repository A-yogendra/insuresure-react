using System.ComponentModel.DataAnnotations;
using InsureSure.Core.Enums;

namespace InsureSure.Core.Entities;

/// <summary>Row of the ClaimChecklist table: which document types a claim type needs.</summary>
public class ClaimChecklistItem
{
    public int Id { get; set; }

    [Display(Name = "Claim type")]
    public ClaimType ClaimType { get; set; }

    [Display(Name = "Document type")]
    public int DocTypeId { get; set; }
    public DocumentType? DocumentType { get; set; }

    [Display(Name = "Mandatory")]
    public bool IsMandatory { get; set; }
}
