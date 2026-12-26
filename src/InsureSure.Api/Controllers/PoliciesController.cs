using InsureSure.Api.Contracts;
using InsureSure.Api.Infrastructure;
using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Infrastructure.Data;
using InsureSure.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Api.Controllers;

[ApiController, Route("api/policies"), Authorize(Roles = AppRoles.Customer)]
public class PoliciesController(AppDbContext db, IPolicyService policies, CurrentUser current) : ControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<PolicyListItemDto>> List()
    {
        var customer = await current.CustomerAsync();
        await policies.RefreshStatusesAsync(customer.CustomerId);
        var rows = await db.Policies.AsNoTracking().Include(p => p.Plan).Include(p => p.Members)
            .Where(p => p.CustomerId == customer.CustomerId).OrderByDescending(p => p.StartDate).ToListAsync();
        var renewed = rows.Where(p => p.PreviousPolicyId.HasValue).Select(p => p.PreviousPolicyId!.Value).ToHashSet();
        var list = new List<PolicyListItemDto>();
        foreach (var p in rows) list.Add(await SummaryAsync(p, !renewed.Contains(p.PolicyId)));
        return list;
    }

    [HttpGet("{id:int}")]
    public async Task<PolicyDetailsDto> Get(int id)
    {
        var customer = await current.CustomerAsync();
        await policies.RefreshStatusesAsync(customer.CustomerId);
        var p = await db.Policies.AsNoTracking()
            .Include(x => x.Plan)
            .Include(x => x.Members).ThenInclude(m => m.Conditions).ThenInclude(c => c.Disease)
            .Include(x => x.Payments)
            .Include(x => x.Claims).ThenInclude(c => c.Member)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.PolicyId == id && x.CustomerId == customer.CustomerId) ?? throw new NotFoundException("Policy not found.");
        var renewal = await db.Policies.AsNoTracking().FirstOrDefaultAsync(x => x.PreviousPolicyId == p.PolicyId);
        var rates = await db.PlanPremiumRates.AsNoTracking().Where(r => r.PlanId == p.PlanId).ToListAsync();

        var chain = new List<PolicyChainDto>();
        var prevId = p.PreviousPolicyId;
        while (prevId.HasValue && chain.Count < 20)
        {
            var prev = await db.Policies.AsNoTracking().FirstOrDefaultAsync(x => x.PolicyId == prevId && x.CustomerId == customer.CustomerId);
            if (prev == null) break;
            chain.Add(new PolicyChainDto(prev.PolicyId, prev.PolicyNumber, prev.StartDate, prev.EndDate, prev.Status));
            prevId = prev.PreviousPolicyId;
        }

        var summary = await SummaryAsync(p, renewal == null);
        return new PolicyDetailsDto(
            summary, p.FirstInceptionDate, p.SumInsured - summary.RemainingSumInsured, p.Plan!.ToSummary(rates),
            p.Members.OrderBy(m => m.Relationship).Select(m => m.ToDto()).ToList(),
            p.Payments.OrderByDescending(x => x.PaidOn).Select(x => new PaymentDto(x.Amount, x.PaidOn, x.Mode, x.Status, x.TransactionRef)).ToList(),
            p.Claims.OrderByDescending(c => c.CreatedOn).Select(c => new PolicyClaimDto(c.ClaimId, c.ClaimNumber, c.Member!.FullName, c.Status, c.ClaimedAmount, c.ApprovedAmount, c.CreatedOn)).ToList(),
            chain, renewal?.PolicyId);
    }

    [HttpPost("quote")]
    public async Task<QuoteDto> Quote(QuoteRequest req)
    {
        await current.CustomerAsync();
        await EnsurePlanAsync(req.PlanId);
        return (await policies.QuoteAsync(req.PlanId, req.SumInsured, req.Members.Select(m => m.ToInput()).ToList())).ToDto();
    }

    /// <summary>Creates the policy in PendingPayment; pay it with POST {id}/pay.</summary>
    [HttpPost]
    public async Task<ActionResult<PolicyListItemDto>> Buy(QuoteRequest req)
    {
        var customer = await current.CustomerAsync();
        await EnsurePlanAsync(req.PlanId);
        var inputs = req.Members.Select(m => m.ToInput()).ToList();
        var quote = await policies.QuoteAsync(req.PlanId, req.SumInsured, inputs);
        if (!quote.IsValid) throw new BadRequestException(quote.Errors);
        var policy = await policies.CreatePendingPolicyAsync(customer.CustomerId, req.PlanId, req.SumInsured, inputs);
        var loaded = await db.Policies.AsNoTracking().Include(p => p.Plan).Include(p => p.Members).FirstAsync(p => p.PolicyId == policy.PolicyId);
        return CreatedAtAction(nameof(Get), new { id = policy.PolicyId }, await SummaryAsync(loaded, true));
    }

    [HttpPost("{id:int}/pay")]
    public async Task<PolicyListItemDto> Pay(int id, PayRequest req)
    {
        var customer = await current.CustomerAsync();
        await policies.PayAsync(id, customer.CustomerId, req.Mode);
        var loaded = await db.Policies.AsNoTracking().Include(p => p.Plan).Include(p => p.Members).FirstAsync(p => p.PolicyId == id);
        return await SummaryAsync(loaded, true);
    }

    [HttpPost("{id:int}/renewal/preview")]
    public async Task<RenewalPreviewDto> PreviewRenewal(int id, RenewalRequest req)
    {
        var customer = await current.CustomerAsync();
        var added = (req.AddedMembers ?? new()).Select(m => m.ToInput()).ToList();
        var p = await policies.PreviewRenewalAsync(id, customer.CustomerId, added);
        return new RenewalPreviewDto(id, p.Terms.StartDate, p.Terms.EndDate, p.Terms.IsContinuous, p.Terms.IsEarly,
            p.CarriedMembers.Select(m => m.ToDto()).ToList(), p.Quote.ToDto(), p.OldPolicy.SumInsured);
    }

    [HttpPost("{id:int}/renewal")]
    public async Task<PolicyListItemDto> Renew(int id, RenewalRequest req)
    {
        var customer = await current.CustomerAsync();
        var added = (req.AddedMembers ?? new()).Select(m => m.ToInput()).ToList();
        var preview = await policies.PreviewRenewalAsync(id, customer.CustomerId, added);
        if (!preview.Quote.IsValid) throw new BadRequestException(preview.Quote.Errors);
        var renewal = await policies.CreateRenewalAsync(id, customer.CustomerId, added);
        var loaded = await db.Policies.AsNoTracking().Include(p => p.Plan).Include(p => p.Members).FirstAsync(p => p.PolicyId == renewal.PolicyId);
        return await SummaryAsync(loaded, true);
    }

    private async Task EnsurePlanAsync(int planId)
    {
        if (!await db.InsurancePlans.AnyAsync(p => p.PlanId == planId && p.IsActive)) throw new NotFoundException("Plan not found.");
    }

    private async Task<PolicyListItemDto> SummaryAsync(Policy p, bool notRenewed)
    {
        var paid = p.Status is PolicyStatus.Active or PolicyStatus.Expired;
        var remaining = paid ? await policies.GetRemainingSumInsuredAsync(p.PolicyId) : p.SumInsured;
        return new PolicyListItemDto(p.PolicyId, p.PolicyNumber, p.Plan!.PlanName, p.Plan.PlanType, p.Status, p.StartDate, p.EndDate, p.SumInsured, remaining,
            p.PremiumAmount, p.Members.Count, paid && notRenewed && p.Plan.IsActive, p.Status == PolicyStatus.PendingPayment);
    }
}
