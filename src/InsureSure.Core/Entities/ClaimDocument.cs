using System.ComponentModel.DataAnnotations;
using InsureSure.Core.Enums;

namespace InsureSure.Core.Entities;

public class ClaimDocument
{
    [Key]
    public int DocumentId { get; set; }

    public int ClaimId { get; set; }
    public Claim? Claim { get; set; }

    public int DocTypeId { get; set; }
    public DocumentType? DocumentType { get; set; }

    [Required, MaxLength(255)]
    public string OriginalFileName { get; set; } = string.Empty;

    /// <summary>GUID-based file name on disk (outside wwwroot).</summary>
    [Required, MaxLength(100)]
    public string StoredFileName { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string ContentType { get; set; } = string.Empty;

    public long SizeBytes { get; set; }
    public DateTime UploadedOn { get; set; }

    public double? BlurScore { get; set; }
    public double? Brightness { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }

    public QualityStatus QualityStatus { get; set; }

    [MaxLength(500)]
    public string? Remarks { get; set; }
}
