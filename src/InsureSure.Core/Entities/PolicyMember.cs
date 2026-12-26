using System.ComponentModel.DataAnnotations;
using InsureSure.Core.Enums;

namespace InsureSure.Core.Entities;

public class PolicyMember
{
    [Key]
    public int MemberId { get; set; }

    public int PolicyId { get; set; }
    public Policy? Policy { get; set; }

    [Required, MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    public DateOnly DateOfBirth { get; set; }
    public Gender Gender { get; set; }
    public Relationship Relationship { get; set; }

    /// <summary>The date this person was first covered. Copied forward on continuous renewal.</summary>
    public DateOnly JoinedDate { get; set; }

    public ICollection<MemberCondition> Conditions { get; set; } = new List<MemberCondition>();
}
