using System.ComponentModel.DataAnnotations;
using InsureSure.Core.Enums;

namespace InsureSure.Core.Entities;

/// <summary>One row per policy year. Renewals create a new row linked through PreviousPolicyId.</summary>
public class Policy
{
    public int PolicyId { get; set; }

    [Required, MaxLength(30)]
    public string PolicyNumber { get; set; } = string.Empty;

    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public int PlanId { get; set; }
    public InsurancePlan? Plan { get; set; }

    public int? PreviousPolicyId { get; set; }
    public Policy? PreviousPolicy { get; set; }

    public decimal SumInsured { get; set; }

    /// <summary>Carried forward on continuous renewals; reset only when renewed after the grace period.</summary>
    public DateOnly FirstInceptionDate { get; set; }

    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    public decimal PremiumAmount { get; set; }

    public PolicyStatus Status { get; set; }

    public ICollection<PolicyMember> Members { get; set; } = new List<PolicyMember>();
    public ICollection<PremiumPayment> Payments { get; set; } = new List<PremiumPayment>();
    public ICollection<Claim> Claims { get; set; } = new List<Claim>();
}
