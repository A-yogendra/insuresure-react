using System.ComponentModel.DataAnnotations;
using InsureSure.Core.Enums;

namespace InsureSure.Core.Entities;

public class ClaimStatusHistory
{
    public int Id { get; set; }

    public int ClaimId { get; set; }
    public Claim? Claim { get; set; }

    public ClaimStatus? OldStatus { get; set; }
    public ClaimStatus NewStatus { get; set; }

    /// <summary>FK to AspNetUsers.Id.</summary>
    [Required, MaxLength(450)]
    public string ChangedBy { get; set; } = string.Empty;

    public DateTime ChangedOn { get; set; }

    [MaxLength(500)]
    public string? Remarks { get; set; }
}
