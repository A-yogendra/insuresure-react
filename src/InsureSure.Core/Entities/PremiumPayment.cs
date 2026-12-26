using System.ComponentModel.DataAnnotations;
using InsureSure.Core.Enums;

namespace InsureSure.Core.Entities;

public class PremiumPayment
{
    [Key]
    public int PaymentId { get; set; }

    public int PolicyId { get; set; }
    public Policy? Policy { get; set; }

    public decimal Amount { get; set; }
    public DateTime PaidOn { get; set; }
    public PaymentMode Mode { get; set; }
    public PaymentStatus Status { get; set; }

    [MaxLength(50)]
    public string? TransactionRef { get; set; }
}
