using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Infrastructure.Services;

public class ClaimWorkflowService : IClaimWorkflowService
{
    private readonly AppDbContext _db;
    public ClaimWorkflowService(AppDbContext db) => _db = db;

    public void ChangeStatus(Claim claim, ClaimStatus newStatus, string userId, string? remarks)
    {
        if (claim.Status == newStatus && claim.ClaimId != 0) return;
        var history = new ClaimStatusHistory
        {
            OldStatus = claim.ClaimId == 0 ? null : claim.Status,
            NewStatus = newStatus,
            ChangedBy = userId,
            ChangedOn = DateTime.Now,
            Remarks = remarks
        };
        claim.Status = newStatus;
        claim.StatusHistory.Add(history);
    }

    public async Task<(Policy Policy, PolicyMember Member)?> ResolveCoveringPolicyAsync(int customerId, PolicyMember member, DateTime admissionDate)
    {
        var day = DateOnly.FromDateTime(admissionDate);
        var row = await _db.Policies
            .Include(p => p.Members)
            .Where(p => p.CustomerId == customerId
                        && (p.Status == PolicyStatus.Active || p.Status == PolicyStatus.Expired)
                        && p.StartDate <= day && day <= p.EndDate
                        && p.Members.Any(m => m.FullName == member.FullName && m.DateOfBirth == member.DateOfBirth))
            .OrderByDescending(p => p.StartDate)
            .FirstOrDefaultAsync();
        if (row == null) return null;
        return (row, row.Members.First(m => m.FullName == member.FullName && m.DateOfBirth == member.DateOfBirth));
    }

    public void MarkChanged(Claim claim, string userId)
    {
        if (claim.Status == ClaimStatus.Ready)
        {
            ChangeStatus(claim, ClaimStatus.ActionRequired, userId, "Claim changed after the readiness check – run the check again.");
        }
    }
}
