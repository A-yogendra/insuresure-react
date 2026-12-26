using System.ComponentModel.DataAnnotations;

namespace InsureSure.Core.Entities;

public class DocumentType
{
    [Key]
    public int DocTypeId { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;
}
