using InsureSure.Api.Contracts;
using InsureSure.Core.Entities;
using InsureSure.Core.Policies;

namespace InsureSure.Api.Infrastructure;

public static class Mapping
{
    public static QuoteDto ToDto(this PremiumQuote q) =>
        new(q.IsValid, q.AnnualPremium, q.BaseRate, q.RatedAge, q.AdultCount, q.ChildCount, q.LoadFactor, q.Errors);

    public static PlanSummaryDto ToSummary(this InsurancePlan p, IEnumerable<PlanPremiumRate> rates)
    {
        var list = rates.Where(r => r.PlanId == p.PlanId).ToList();
        return new PlanSummaryDto(p.PlanId, p.PlanName, p.PlanType, p.MinEntryAge, p.MaxEntryAge, p.RoomRentPercent, p.IcuRentPercent, p.CoPayPercent,
            p.Deductible, p.InitialWaitingDays, p.PedWaitingMonths, p.DefaultSpecificWaitingMonths, p.FloaterAdultLoadPercent, p.FloaterChildLoadPercent,
            list.Count == 0 ? 0 : list.Min(r => r.AnnualPremium), list.Select(r => r.SumInsured).Distinct().OrderBy(v => v).ToList());
    }

    public static MemberDto ToDto(this PolicyMember m) => new(
        m.MemberId, m.FullName, m.DateOfBirth, PremiumCalculator.AgeOn(m.DateOfBirth, DateOnly.FromDateTime(DateTime.Today)), m.Gender, m.Relationship, m.JoinedDate,
        m.Conditions.Select(c => new ConditionDto(c.Disease?.Name ?? "", c.Disease?.Icd10Code ?? "", c.DeclaredOn)).ToList());

    public static DocumentDto ToDto(this ClaimDocument d) => new(
        d.DocumentId, d.DocTypeId, d.DocumentType?.Name ?? "", d.OriginalFileName, d.ContentType, d.SizeBytes, d.UploadedOn, d.QualityStatus, d.Remarks, d.BlurScore, d.Brightness);

    public static StatusHistoryDto ToDto(this ClaimStatusHistory h, IReadOnlyDictionary<string, string> names) =>
        new(h.OldStatus, h.NewStatus, names.TryGetValue(h.ChangedBy, out var n) ? n : "System", h.ChangedOn, h.Remarks);

    public static Core.Interfaces.NewMemberInput ToInput(this MemberInput m) =>
        new(m.FullName.Trim(), m.DateOfBirth, m.Gender, m.Relationship, m.DiseaseIds ?? new List<int>());
}
