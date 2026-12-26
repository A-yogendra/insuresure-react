using InsureSure.Core.Reports;
using InsureSure.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Infrastructure.Reports;

/// <summary>Loads a claim with everything the readiness report needs. Authorisation is the caller's job.</summary>
public sealed class ReadinessReportLoader
{
    private readonly AppDbContext _db;
    public ReadinessReportLoader(AppDbContext db) => _db = db;

    public async Task<ReadinessReport?> LoadAsync(int claimId)
    {
        var claim = await _db.Claims.AsNoTracking()
            .Include(c => c.Policy).ThenInclude(p => p!.Plan)
            .Include(c => c.Member).Include(c => c.Hospital).Include(c => c.Disease)
            .Include(c => c.BillItems).ThenInclude(b => b.Category)
            .Include(c => c.Documents).ThenInclude(d => d.DocumentType)
            .Include(c => c.RuleResults)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.ClaimId == claimId);
        if (claim == null) return null;
        var checklist = await _db.ClaimChecklist.AsNoTracking().Include(c => c.DocumentType).Where(c => c.ClaimType == claim.ClaimType).ToListAsync();
        return ReadinessReport.From(claim, checklist);
    }
}
