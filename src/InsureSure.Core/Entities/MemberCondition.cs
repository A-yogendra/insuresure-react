namespace InsureSure.Core.Entities;

/// <summary>A declared pre-existing disease.</summary>
public class MemberCondition
{
    public int Id { get; set; }

    public int MemberId { get; set; }
    public PolicyMember? Member { get; set; }

    public int DiseaseId { get; set; }
    public Disease? Disease { get; set; }

    public DateOnly DeclaredOn { get; set; }
}
