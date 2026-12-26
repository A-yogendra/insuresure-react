using InsureSure.Api.Contracts;
using InsureSure.Api.Infrastructure;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Infrastructure.Data;
using InsureSure.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Api.Controllers;

[ApiController, Route("api/dashboard"), Authorize]
public class DashboardController(AppDbContext db, CurrentUser current, IPolicyService policies) : ControllerBase
{
    public record ActivePolicyDto(int Id, string Number, string PlanName, DateOnly EndDate, decimal SumInsured, decimal Remaining, int Members);
    public record CustomerDashboard(string Name, IReadOnlyList<ActivePolicyDto> ActivePolicies, IReadOnlyList<PolicyListItemDto> PendingPayment,
        IReadOnlyList<ClaimListItemDto> RecentClaims, int OpenClaims, decimal ApprovedTotal, decimal TotalCover);
    public record OfficerDashboard(int Submitted, int UnderReview, int AssignedToMe, int DecidedLast30Days, Dictionary<string, int> QueueByBand,
        IReadOnlyList<QueueItemDto> Oldest, IReadOnlyList<DayCount> DecisionsByDay);
    public record DayCount(DateOnly Day, int Approved, int Rejected);
    public record AdminDashboard(Dictionary<string, int> Counts, Dictionary<string, int> ClaimsByStatus, IReadOnlyList<AuditLogDto> RecentAudit, decimal ApprovedTotal);

    [HttpGet("customer"), Authorize(Roles = AppRoles.Customer)]
    public async Task<CustomerDashboard> Customer()
    {
        var customer = await current.CustomerAsync();
        await policies.RefreshStatusesAsync(customer.CustomerId);
        var rows = await db.Policies.AsNoTracking().Include(p => p.Plan).Include(p => p.Members).Where(p => p.CustomerId == customer.CustomerId).ToListAsync();
        var active = new List<ActivePolicyDto>();
        foreach (var p in rows.Where(p => p.Status == PolicyStatus.Active).OrderBy(p => p.StartDate))
            active.Add(new ActivePolicyDto(p.PolicyId, p.PolicyNumber, p.Plan!.PlanName, p.EndDate, p.SumInsured, await policies.GetRemainingSumInsuredAsync(p.PolicyId), p.Members.Count));
        var pending = rows.Where(p => p.Status == PolicyStatus.PendingPayment).Select(p => new PolicyListItemDto(p.PolicyId, p.PolicyNumber, p.Plan!.PlanName,
            p.Plan.PlanType, p.Status, p.StartDate, p.EndDate, p.SumInsured, p.SumInsured, p.PremiumAmount, p.Members.Count, false, true)).ToList();
        var claims = db.Claims.AsNoTracking().Where(c => c.Policy!.CustomerId == customer.CustomerId);
        var recent = await claims.Include(c => c.Member).Include(c => c.Hospital).Include(c => c.Disease).OrderByDescending(c => c.CreatedOn).Take(5).ToListAsync();
        return new CustomerDashboard(customer.FullName, active, pending, recent.Select(ClaimsController.ToListItem).ToList(),
            await claims.CountAsync(c => c.Status != ClaimStatus.Approved && c.Status != ClaimStatus.PartiallyApproved && c.Status != ClaimStatus.Rejected),
            await claims.SumAsync(c => c.ApprovedAmount ?? 0m), active.Sum(a => a.SumInsured));
    }

    [HttpGet("officer"), Authorize(Roles = AppRoles.Officer)]
    public async Task<OfficerDashboard> Officer()
    {
        var since = DateTime.Now.AddDays(-30);
        var queue = db.Claims.AsNoTracking().Where(c => c.Status == ClaimStatus.Submitted || c.Status == ClaimStatus.UnderReview);
        var oldest = await queue.Include(c => c.Member).Include(c => c.Hospital).Include(c => c.Disease).Include(c => c.Policy).ThenInclude(p => p!.Customer)
            .OrderBy(c => c.SubmittedOn).Take(6).ToListAsync();
        var names = await OfficerController.NamesAsync(db, oldest.Select(c => c.AssignedOfficerId));
        var decisions = await db.ClaimStatusHistory.AsNoTracking().Where(h => h.ChangedOn >= since &&
            (h.NewStatus == ClaimStatus.Approved || h.NewStatus == ClaimStatus.PartiallyApproved || h.NewStatus == ClaimStatus.Rejected)).ToListAsync();
        var days = Enumerable.Range(0, 30).Select(i => DateOnly.FromDateTime(DateTime.Today.AddDays(-29 + i))).Select(d => new DayCount(d,
            decisions.Count(h => DateOnly.FromDateTime(h.ChangedOn) == d && h.NewStatus != ClaimStatus.Rejected),
            decisions.Count(h => DateOnly.FromDateTime(h.ChangedOn) == d && h.NewStatus == ClaimStatus.Rejected))).ToList();
        return new OfficerDashboard(
            await queue.CountAsync(c => c.Status == ClaimStatus.Submitted), await queue.CountAsync(c => c.Status == ClaimStatus.UnderReview),
            await queue.CountAsync(c => c.AssignedOfficerId == current.Id), decisions.Count,
            (await queue.Where(c => c.ScoreBand != null).GroupBy(c => c.ScoreBand!.Value).Select(g => new { g.Key, N = g.Count() }).ToListAsync())
                .ToDictionary(x => x.Key.ToString(), x => x.N),
            oldest.Select(c => OfficerController.ToQueueItem(c, names, current.Id)).ToList(), days);
    }

    [HttpGet("admin"), Authorize(Roles = AppRoles.Admin)]
    public async Task<AdminDashboard> Admin()
    {
        var counts = new Dictionary<string, int>
        {
            ["Customers"] = await db.Customers.CountAsync(), ["Policies"] = await db.Policies.CountAsync(), ["Claims"] = await db.Claims.CountAsync(),
            ["Plans"] = await db.InsurancePlans.CountAsync(), ["Diseases"] = await db.Diseases.CountAsync(), ["Hospitals"] = await db.Hospitals.CountAsync(),
        };
        var byStatus = (await db.Claims.GroupBy(c => c.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync()).ToDictionary(x => x.Key.ToString(), x => x.N);
        var audit = await AdminController.AuditAsync(db, 8);
        return new AdminDashboard(counts, byStatus, audit, await db.Claims.SumAsync(c => c.ApprovedAmount ?? 0m));
    }
}
