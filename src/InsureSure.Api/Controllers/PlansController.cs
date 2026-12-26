using InsureSure.Api.Contracts;
using InsureSure.Api.Infrastructure;
using InsureSure.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Api.Controllers;

[ApiController, Route("api/plans"), AllowAnonymous]
public class PlansController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<PlanSummaryDto>> List()
    {
        var plans = await db.InsurancePlans.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.PlanId).ToListAsync();
        var rates = await db.PlanPremiumRates.AsNoTracking().ToListAsync();
        return plans.Select(p => p.ToSummary(rates));
    }

    [HttpGet("{id:int}")]
    public async Task<PlanDetailsDto> Get(int id)
    {
        var plan = await db.InsurancePlans.AsNoTracking().FirstOrDefaultAsync(p => p.PlanId == id && p.IsActive) ?? throw new NotFoundException("Plan not found.");
        var rates = await db.PlanPremiumRates.AsNoTracking().Where(r => r.PlanId == id).OrderBy(r => r.SumInsured).ThenBy(r => r.AgeFrom).ToListAsync();
        var rules = await db.PlanDiseaseRules.AsNoTracking().Include(r => r.Disease).Where(r => r.PlanId == id).OrderBy(r => r.Disease!.Name).ToListAsync();
        return new PlanDetailsDto(plan.ToSummary(rates),
            rates.Select(r => new RateDto(r.AgeFrom, r.AgeTo, r.SumInsured, r.AnnualPremium)).ToList(),
            rules.Select(r => new DiseaseRuleDto(r.Disease!.Name, r.Disease.Icd10Code, r.WaitingMonths, r.SubLimitAmount)).ToList());
    }
}
