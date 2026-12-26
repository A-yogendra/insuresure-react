using System.ComponentModel.DataAnnotations;
using InsureSure.Core.Enums;

namespace InsureSure.Core.Entities;

public class Claim
{
    public int ClaimId { get; set; }

    [Required, MaxLength(30)]
    public string ClaimNumber { get; set; } = string.Empty;

    /// <summary>The policy-year row covering the admission date.</summary>
    public int PolicyId { get; set; }
    public Policy? Policy { get; set; }

    public int MemberId { get; set; }
    public PolicyMember? Member { get; set; }

    public int HospitalId { get; set; }
    public Hospital? Hospital { get; set; }

    public int DiseaseId { get; set; }
    public Disease? Disease { get; set; }

    public ClaimType ClaimType { get; set; }

    public DateTime AdmissionDate { get; set; }
    public DateTime DischargeDate { get; set; }

    /// <summary>The total printed on the hospital's final bill.</summary>
    public decimal EnteredBillTotal { get; set; }

    /// <summary>The sum of the payment receipts.</summary>
    public decimal EnteredReceiptsTotal { get; set; }

    public decimal ClaimedAmount { get; set; }

    public EligibilityResult? EligibilityResult { get; set; }
    public int? LikelihoodScore { get; set; }
    public ScoreBand? ScoreBand { get; set; }

    public decimal? EstimatedPayable { get; set; }
    public decimal? CustomerPays { get; set; }
    public decimal? ApprovedAmount { get; set; }

    public ClaimStatus Status { get; set; }

    [MaxLength(450)]
    public string? AssignedOfficerId { get; set; }

    public DateTime CreatedOn { get; set; }
    public DateTime? LastAssessedOn { get; set; }
    public DateTime? SubmittedOn { get; set; }

    public ICollection<ClaimBillItem> BillItems { get; set; } = new List<ClaimBillItem>();
    public ICollection<ClaimDocument> Documents { get; set; } = new List<ClaimDocument>();
    public ICollection<RuleEvaluationResult> RuleResults { get; set; } = new List<RuleEvaluationResult>();
    public ICollection<ClaimStatusHistory> StatusHistory { get; set; } = new List<ClaimStatusHistory>();
}
