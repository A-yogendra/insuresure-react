using InsureSure.Api.Contracts;
using InsureSure.Api.Infrastructure;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Core.Rules;
using InsureSure.Infrastructure.Data;
using InsureSure.Infrastructure.Identity;
using InsureSure.Infrastructure.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClaimEntity = InsureSure.Core.Entities.Claim;

namespace InsureSure.Api.Controllers;

[ApiController, Route("api/officer"), Authorize(Roles = AppRoles.Officer)]
public class OfficerController(AppDbContext db, CurrentUser current, IClaimDecisionService decisions, IPolicyService policies,
    ReadinessReportLoader reports, IReportService pdf) : ControllerBase
{
    /// <param name="status">Open (default: Submitted + UnderReview), Submitted, UnderReview or Decided.</param>
    [HttpGet("queue")]
    public async Task<IEnumerable<QueueItemDto>> Queue(string? status, ScoreBand? band, bool mine = false, string? q = null)
    {
        var query = db.Claims.AsNoTracking().Include(c => c.Member).Include(c => c.Disease).Include(c => c.Hospital)
            .Include(c => c.Policy).ThenInclude(p => p!.Customer).AsQueryable();
        query = (status ?? "Open") switch
        {
            "Submitted" => query.Where(c => c.Status == ClaimStatus.Submitted),
            "UnderReview" => query.Where(c => c.Status == ClaimStatus.UnderReview),
            "Decided" => query.Where(c => (c.Status == ClaimStatus.Approved || c.Status == ClaimStatus.PartiallyApproved || c.Status == ClaimStatus.Rejected) && c.SubmittedOn != null),
            _ => query.Where(c => c.Status == ClaimStatus.Submitted || c.Status == ClaimStatus.UnderReview)
        };
        if (band.HasValue) query = query.Where(c => c.ScoreBand == band);
        if (mine) query = query.Where(c => c.AssignedOfficerId == current.Id);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.Trim();
            query = query.Where(c => c.ClaimNumber.Contains(t) || c.Member!.FullName.Contains(t) || c.Policy!.Customer!.FullName.Contains(t));
        }
        var claims = await query.OrderBy(c => c.Status == ClaimStatus.UnderReview ? 0 : 1).ThenBy(c => c.SubmittedOn).Take(300).ToListAsync();
        var names = await NamesAsync(db, claims.Select(c => c.AssignedOfficerId));
        return claims.Select(c => ToQueueItem(c, names, current.Id));
    }

    /// <summary>Opening a submitted claim moves it to UnderReview (and assigns it if unassigned).</summary>
    [HttpGet("claims/{id:int}")]
    public async Task<OfficerClaimDto> Get(int id)
    {
        if (!await db.Claims.AnyAsync(c => c.ClaimId == id && c.SubmittedOn != null)) throw new NotFoundException("Claim not found.");
        await decisions.OpenAsync(id, current.Id);
        return await BuildAsync(id);
    }

    [HttpPost("claims/{id:int}/assign")]
    public async Task<OfficerClaimDto> Assign(int id)
    {
        await decisions.AssignToSelfAsync(id, current.Id);
        return await BuildAsync(id);
    }

    [HttpPost("claims/{id:int}/decision")]
    public async Task<OfficerClaimDto> Decide(int id, DecisionRequest req)
    {
        await decisions.DecideAsync(id, current.Id, req.Decision, req.ApprovedAmount, req.Remarks.Trim());
        return await BuildAsync(id);
    }

    [HttpGet("claims/{id:int}/report.pdf")]
    public async Task<IActionResult> ReportPdf(int id)
    {
        if (!await db.Claims.AnyAsync(c => c.ClaimId == id && c.SubmittedOn != null)) throw new NotFoundException("Claim not found.");
        var report = await reports.LoadAsync(id) ?? throw new NotFoundException("Report not found.");
        return File(pdf.RenderPdf(report), "application/pdf", $"Readiness-{report.ClaimNumber}.pdf");
    }

    private async Task<OfficerClaimDto> BuildAsync(int id)
    {
        var c = await db.Claims.AsNoTracking()
            .Include(x => x.Policy).ThenInclude(p => p!.Customer)
            .Include(x => x.Member).Include(x => x.Disease).Include(x => x.Hospital)
            .Include(x => x.Documents).ThenInclude(d => d.DocumentType)
            .Include(x => x.StatusHistory)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.ClaimId == id) ?? throw new NotFoundException("Claim not found.");
        var report = await reports.LoadAsync(id) ?? throw new NotFoundException("Report not found.");
        var names = await NamesAsync(db, c.StatusHistory.Select(h => h.ChangedBy).Append(c.AssignedOfficerId));
        var remaining = await policies.GetRemainingSumInsuredAsync(c.PolicyId, c.ClaimId);
        var customer = c.Policy!.Customer!;
        return new OfficerClaimDto(ToQueueItem(c, names, current.Id), report, customer.Email, customer.Phone, customer.City, remaining,
            Math.Min(c.EstimatedPayable ?? 0m, remaining), DecisionRules.IsReviewable(c.Status),
            c.Documents.OrderBy(d => d.DocTypeId).Select(d => d.ToDto()).ToList(),
            c.StatusHistory.OrderBy(h => h.ChangedOn).Select(h => h.ToDto(names)).ToList());
    }

    internal static QueueItemDto ToQueueItem(ClaimEntity c, IReadOnlyDictionary<string, string> names, string me) => new(
        c.ClaimId, c.ClaimNumber, c.Policy?.Customer?.FullName ?? "", c.Member?.FullName ?? "", c.Member?.Relationship ?? Relationship.Self,
        c.Disease == null ? "" : $"{c.Disease.Name} ({c.Disease.Icd10Code})", c.Hospital?.Name ?? "", c.ClaimType, c.SubmittedOn, c.LikelihoodScore,
        c.ScoreBand, c.EnteredBillTotal, c.EstimatedPayable, c.Status,
        c.AssignedOfficerId != null && names.TryGetValue(c.AssignedOfficerId, out var n) ? n : null, c.AssignedOfficerId == me);

    internal static async Task<Dictionary<string, string>> NamesAsync(AppDbContext db, IEnumerable<string?> ids)
    {
        var list = ids.Where(i => i != null).Distinct().ToList();
        return await db.Users.Where(u => list.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName ?? u.Email ?? u.Id);
    }
}
