using System.ComponentModel.DataAnnotations;
using InsureSure.Core.Enums;

namespace InsureSure.Core.Entities;

public class RuleEvaluationResult
{
    [Key]
    public int ResultId { get; set; }

    public int ClaimId { get; set; }
    public Claim? Claim { get; set; }

    [Required, MaxLength(100)]
    public string RuleName { get; set; } = string.Empty;

    public bool Passed { get; set; }
    public RuleSeverity Severity { get; set; }

    /// <summary>Negative for penalties; 0 for passed and Info results.</summary>
    public int ScoreImpact { get; set; }

    [Required, MaxLength(500)]
    public string Message { get; set; } = string.Empty;

    public DateTime EvaluatedOn { get; set; }
}
