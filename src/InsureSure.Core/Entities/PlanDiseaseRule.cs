using System.ComponentModel.DataAnnotations;

namespace InsureSure.Core.Entities;

public class PlanDiseaseRule
{
    public int Id { get; set; }

    [Display(Name = "Plan")]
    public int PlanId { get; set; }
    public InsurancePlan? Plan { get; set; }

    [Display(Name = "Disease")]
    public int DiseaseId { get; set; }
    public Disease? Disease { get; set; }

    [Range(0, 36), Display(Name = "Waiting months (blank = plan default)")]
    public int? WaitingMonths { get; set; }

    [Range(typeof(decimal), "0", "100000000"), Display(Name = "Sub-limit (₹)")]
    public decimal? SubLimitAmount { get; set; }
}
