using System.ComponentModel.DataAnnotations;

namespace InsureSure.Core.Entities;

public class ClaimBillItem
{
    [Key]
    public int BillItemId { get; set; }

    public int ClaimId { get; set; }
    public Claim? Claim { get; set; }

    public int CategoryId { get; set; }
    public BillCategory? Category { get; set; }

    public int? NonPayableItemId { get; set; }
    public NonPayableItem? NonPayableItem { get; set; }

    [Required, MaxLength(200)]
    public string Description { get; set; } = string.Empty;

    public DateOnly BillDate { get; set; }

    /// <summary>Room and ICU rows only.</summary>
    public int? Days { get; set; }

    /// <summary>Room and ICU rows only.</summary>
    public decimal? RatePerDay { get; set; }

    public decimal BilledAmount { get; set; }
    public decimal PayableAmount { get; set; }
    public decimal DeductedAmount { get; set; }

    [MaxLength(200)]
    public string? DeductionReason { get; set; }
}
