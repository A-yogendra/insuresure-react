using InsureSure.Api.Contracts;
using InsureSure.Api.Infrastructure;
using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Core.Policies;
using InsureSure.Infrastructure.Data;
using InsureSure.Infrastructure.Identity;
using InsureSure.Infrastructure.Reports;
using InsureSure.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClaimEntity = InsureSure.Core.Entities.Claim;

namespace InsureSure.Api.Controllers;

[ApiController, Route("api/claims"), Authorize(Roles = AppRoles.Customer)]
public class ClaimsController(
    AppDbContext db, CurrentUser current, IPolicyService policies, IClaimWorkflowService workflow, IFileStorageService files,
    IRuleSettingsProvider settings, IClaimReadinessService readiness, IDocumentQualityRefresher quality, ReadinessReportLoader reports,
    IReportService pdf) : ControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<ClaimListItemDto>> List()
    {
        var customer = await current.CustomerAsync();
        var claims = await db.Claims.AsNoTracking().Include(c => c.Member).Include(c => c.Hospital).Include(c => c.Disease)
            .Where(c => c.Policy!.CustomerId == customer.CustomerId).OrderByDescending(c => c.CreatedOn).ToListAsync();
        return claims.Select(ToListItem);
    }

    /// <summary>One option per insured person: the member row of their most recent paid policy year.</summary>
    [HttpGet("members")]
    public async Task<IEnumerable<ClaimMemberOption>> Members()
    {
        var customer = await current.CustomerAsync();
        await policies.RefreshStatusesAsync(customer.CustomerId);
        var rows = await db.PolicyMembers.AsNoTracking().Include(m => m.Policy).ThenInclude(p => p!.Plan)
            .Where(m => m.Policy!.CustomerId == customer.CustomerId && (m.Policy.Status == PolicyStatus.Active || m.Policy.Status == PolicyStatus.Expired))
            .ToListAsync();
        return rows.GroupBy(m => (m.FullName, m.DateOfBirth))
            .Select(g => g.OrderByDescending(m => m.Policy!.StartDate).First())
            .OrderBy(m => m.Relationship)
            .Select(m => new ClaimMemberOption(m.MemberId, m.FullName, m.Relationship, m.Policy!.Plan!.PlanName, m.Policy.PolicyNumber));
    }

    [HttpPost]
    public async Task<ActionResult<ClaimDetailsDto>> Create(ClaimInput input)
    {
        var customer = await current.CustomerAsync();
        await policies.RefreshStatusesAsync(customer.CustomerId);
        var member = await OwnedMemberAsync(customer.CustomerId, input.MemberId);
        await ValidateReferencesAsync(input);
        var claim = new ClaimEntity { ClaimNumber = ReferenceNumbers.Claim(DateOnly.FromDateTime(DateTime.Today), Random.Shared), CreatedOn = DateTime.Now };
        await ApplyAsync(claim, input, customer.CustomerId, member);
        workflow.ChangeStatus(claim, ClaimStatus.Draft, current.Id, "Claim created");
        db.Claims.Add(claim);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = claim.ClaimId }, await DetailsAsync(claim.ClaimId, customer.CustomerId));
    }

    [HttpGet("{id:int}")]
    public async Task<ClaimDetailsDto> Get(int id) => await DetailsAsync(id, (await current.CustomerAsync()).CustomerId);

    [HttpPut("{id:int}")]
    public async Task<ClaimDetailsDto> Update(int id, ClaimInput input)
    {
        var customer = await current.CustomerAsync();
        var claim = await EditableClaimAsync(id, customer.CustomerId);
        var member = await OwnedMemberAsync(customer.CustomerId, input.MemberId);
        await ValidateReferencesAsync(input);
        await ApplyAsync(claim, input, customer.CustomerId, member);
        workflow.MarkChanged(claim, current.Id);
        await db.SaveChangesAsync();
        return await DetailsAsync(id, customer.CustomerId);
    }

    // ---------- bill items ----------
    [HttpPost("{id:int}/bill-items")]
    public async Task<ClaimDetailsDto> AddBillItem(int id, BillItemInput input)
    {
        var customer = await current.CustomerAsync();
        var claim = await db.Claims.Include(c => c.BillItems).ThenInclude(b => b.Category)
            .FirstOrDefaultAsync(c => c.ClaimId == id && c.Policy!.CustomerId == customer.CustomerId) ?? throw new NotFoundException("Claim not found.");
        if (!ClaimStates.IsEditable(claim.Status)) throw new BadRequestException("This claim can no longer be changed.");

        var category = await db.BillCategories.FindAsync(input.CategoryId) ?? throw new BadRequestException("Choose a bill category.");
        int? days = input.Days;
        decimal? rate = input.RatePerDay;
        if (category.IsRoomOrIcu)
        {
            var errors = new List<string>();
            if (days is null or <= 0) errors.Add("Room and ICU lines need the number of days.");
            if (rate is null or <= 0) errors.Add("Room and ICU lines need the rate per day.");
            // Phase 1 assumption: at most one ward line and one ICU line per claim.
            if (claim.BillItems.Any(b => b.Category!.IsRoomRent == category.IsRoomRent && b.Category.IsIcu == category.IsIcu))
                errors.Add($"This claim already has a {category.Name} line. Delete it first (one ward and one ICU line per claim).");
            if (errors.Count > 0) throw new BadRequestException(errors);
        }
        else
        {
            days = null;
            rate = null;
        }
        if (input.NonPayableItemId.HasValue && !await db.NonPayableItems.AnyAsync(n => n.ItemId == input.NonPayableItemId))
            throw new BadRequestException("Unknown non-payable item.");

        claim.BillItems.Add(new ClaimBillItem
        {
            CategoryId = category.CategoryId, NonPayableItemId = input.NonPayableItemId, Description = input.Description.Trim(),
            BillDate = input.BillDate, Days = days, RatePerDay = rate, BilledAmount = input.BilledAmount
        });
        workflow.MarkChanged(claim, current.Id);
        await db.SaveChangesAsync();
        return await DetailsAsync(id, customer.CustomerId);
    }

    [HttpDelete("{id:int}/bill-items/{itemId:int}")]
    public async Task<ClaimDetailsDto> DeleteBillItem(int id, int itemId)
    {
        var customer = await current.CustomerAsync();
        var claim = await db.Claims.Include(c => c.BillItems).FirstOrDefaultAsync(c => c.ClaimId == id && c.Policy!.CustomerId == customer.CustomerId)
            ?? throw new NotFoundException("Claim not found.");
        if (!ClaimStates.IsEditable(claim.Status)) throw new BadRequestException("This claim can no longer be changed.");
        var item = claim.BillItems.FirstOrDefault(b => b.BillItemId == itemId) ?? throw new NotFoundException("Bill line not found.");
        db.ClaimBillItems.Remove(item);
        workflow.MarkChanged(claim, current.Id);
        await db.SaveChangesAsync();
        return await DetailsAsync(id, customer.CustomerId);
    }

    // ---------- documents ----------
    [HttpPost("{id:int}/documents"), RequestSizeLimit(60 * 1024 * 1024)]
    public async Task<ClaimDetailsDto> Upload(int id, [FromForm] int docTypeId, IFormFile? file)
    {
        var customer = await current.CustomerAsync();
        var claim = await EditableClaimAsync(id, customer.CustomerId);
        if (file == null || file.Length == 0) throw new BadRequestException("Choose a file to upload.");
        if (!await db.DocumentTypes.AnyAsync(d => d.DocTypeId == docTypeId)) throw new BadRequestException("Choose a document type.");

        var s = await settings.GetAsync();
        StoredFile stored;
        await using (var stream = file.OpenReadStream())
            stored = await files.SaveAsync(claim.ClaimId, stream, Path.GetFileName(file.FileName), s.MaxFileSizeMB * 1024L * 1024L);

        var doc = new ClaimDocument
        {
            ClaimId = claim.ClaimId, DocTypeId = docTypeId, OriginalFileName = Path.GetFileName(file.FileName), StoredFileName = stored.StoredFileName,
            ContentType = stored.ContentType, SizeBytes = stored.SizeBytes, UploadedOn = DateTime.Now, QualityStatus = QualityStatus.NotChecked
        };
        await quality.RefreshAsync(new[] { doc }); // OpenCV blur / brightness / size check
        db.ClaimDocuments.Add(doc);
        workflow.MarkChanged(claim, current.Id);
        await db.SaveChangesAsync();
        return await DetailsAsync(id, customer.CustomerId);
    }

    [HttpDelete("{id:int}/documents/{documentId:int}")]
    public async Task<ClaimDetailsDto> DeleteDocument(int id, int documentId)
    {
        var customer = await current.CustomerAsync();
        var claim = await db.Claims.Include(c => c.Documents).FirstOrDefaultAsync(c => c.ClaimId == id && c.Policy!.CustomerId == customer.CustomerId)
            ?? throw new NotFoundException("Claim not found.");
        if (!ClaimStates.IsEditable(claim.Status)) throw new BadRequestException("This claim can no longer be changed.");
        var doc = claim.Documents.FirstOrDefault(d => d.DocumentId == documentId) ?? throw new NotFoundException("Document not found.");
        db.ClaimDocuments.Remove(doc);
        workflow.MarkChanged(claim, current.Id);
        await db.SaveChangesAsync();
        files.Delete(claim.ClaimId, doc.StoredFileName);
        return await DetailsAsync(id, customer.CustomerId);
    }

    // ---------- readiness ----------
    [HttpPost("{id:int}/check")]
    public async Task<CheckResultDto> Check(int id)
    {
        var customer = await current.CustomerAsync();
        await OwnedClaimAsync(id, customer.CustomerId);
        var a = await readiness.CheckReadinessAsync(id, current.Id);
        var message = a.Status switch
        {
            ClaimStatus.Ready => $"Ready to submit. Likelihood score {a.Score.Score} ({a.Score.Band}).",
            ClaimStatus.ActionRequired => $"Action required: fix the flagged items and check again. Current score {a.Score.Score} ({a.Score.Band}).",
            _ => "Not eligible: see the blocking rules."
        };
        var claim = await db.Claims.AsNoTracking().FirstAsync(c => c.ClaimId == id);
        return new CheckResultDto(a.Status, a.Score.Score, a.Score.Band, claim.EstimatedPayable ?? 0, message);
    }

    [HttpPost("{id:int}/submit")]
    public async Task<ClaimDetailsDto> Submit(int id)
    {
        var customer = await current.CustomerAsync();
        await OwnedClaimAsync(id, customer.CustomerId);
        await readiness.SubmitAsync(id, current.Id);
        return await DetailsAsync(id, customer.CustomerId);
    }

    [HttpGet("{id:int}/report")]
    public async Task<Core.Reports.ReadinessReport> Report(int id)
    {
        var customer = await current.CustomerAsync();
        await OwnedClaimAsync(id, customer.CustomerId);
        return await reports.LoadAsync(id) ?? throw new NotFoundException("Report not found.");
    }

    [HttpGet("{id:int}/report.pdf")]
    public async Task<IActionResult> ReportPdf(int id)
    {
        var customer = await current.CustomerAsync();
        await OwnedClaimAsync(id, customer.CustomerId);
        var report = await reports.LoadAsync(id) ?? throw new NotFoundException("Report not found.");
        return File(pdf.RenderPdf(report), "application/pdf", $"Readiness-{report.ClaimNumber}.pdf");
    }

    // ---------- helpers ----------
    internal static ClaimListItemDto ToListItem(ClaimEntity c) => new(
        c.ClaimId, c.ClaimNumber, c.Member?.FullName ?? "", c.Hospital == null ? "" : $"{c.Hospital.Name}, {c.Hospital.City}",
        c.Disease == null ? "" : $"{c.Disease.Name} ({c.Disease.Icd10Code})", c.ClaimType, c.AdmissionDate, c.EnteredBillTotal, c.ClaimedAmount,
        c.LikelihoodScore, c.ScoreBand, c.EstimatedPayable, c.ApprovedAmount, c.Status, c.CreatedOn);

    private async Task<ClaimEntity> OwnedClaimAsync(int id, int customerId) =>
        await db.Claims.Include(c => c.Policy).FirstOrDefaultAsync(c => c.ClaimId == id && c.Policy!.CustomerId == customerId) ?? throw new NotFoundException("Claim not found.");

    private async Task<ClaimEntity> EditableClaimAsync(int id, int customerId)
    {
        var claim = await OwnedClaimAsync(id, customerId);
        if (!ClaimStates.IsEditable(claim.Status)) throw new BadRequestException("This claim has been submitted and can no longer be changed.");
        return claim;
    }

    private async Task<PolicyMember> OwnedMemberAsync(int customerId, int memberId) =>
        await db.PolicyMembers.Include(m => m.Policy).FirstOrDefaultAsync(m => m.MemberId == memberId && m.Policy!.CustomerId == customerId)
        ?? throw new BadRequestException("Choose one of your insured members.");

    private async Task ValidateReferencesAsync(ClaimInput input)
    {
        var errors = new List<string>();
        if (!await db.Hospitals.AnyAsync(h => h.HospitalId == input.HospitalId)) errors.Add("Unknown hospital.");
        if (!await db.Diseases.AnyAsync(d => d.DiseaseId == input.DiseaseId)) errors.Add("Unknown diagnosis.");
        if (errors.Count > 0) throw new BadRequestException(errors);
    }

    /// <summary>Links the claim to the policy-year row covering the admission date (or the member's own row; the check then blocks).</summary>
    private async Task ApplyAsync(ClaimEntity claim, ClaimInput input, int customerId, PolicyMember member)
    {
        var covering = await workflow.ResolveCoveringPolicyAsync(customerId, member, input.AdmissionDate);
        claim.PolicyId = covering?.Policy.PolicyId ?? member.PolicyId;
        claim.MemberId = covering?.Member.MemberId ?? member.MemberId;
        claim.HospitalId = input.HospitalId;
        claim.DiseaseId = input.DiseaseId;
        claim.ClaimType = input.ClaimType;
        claim.AdmissionDate = input.AdmissionDate;
        claim.DischargeDate = input.DischargeDate;
        claim.EnteredBillTotal = input.EnteredBillTotal;
        claim.EnteredReceiptsTotal = input.EnteredReceiptsTotal;
        claim.ClaimedAmount = input.ClaimedAmount;
    }

    private async Task<ClaimDetailsDto> DetailsAsync(int id, int customerId)
    {
        var c = await db.Claims.AsNoTracking()
            .Include(x => x.Policy).ThenInclude(p => p!.Plan)
            .Include(x => x.Member).Include(x => x.Hospital).Include(x => x.Disease)
            .Include(x => x.BillItems).ThenInclude(b => b.Category)
            .Include(x => x.BillItems).ThenInclude(b => b.NonPayableItem)
            .Include(x => x.Documents).ThenInclude(d => d.DocumentType)
            .Include(x => x.RuleResults)
            .Include(x => x.StatusHistory)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.ClaimId == id && x.Policy!.CustomerId == customerId) ?? throw new NotFoundException("Claim not found.");

        var s = await settings.GetAsync();
        var checklist = await db.ClaimChecklist.AsNoTracking().Include(x => x.DocumentType)
            .Where(x => x.ClaimType == c.ClaimType).OrderByDescending(x => x.IsMandatory).ThenBy(x => x.DocTypeId).ToListAsync();
        var names = await db.Users.Where(u => c.StatusHistory.Select(h => h.ChangedBy).Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName ?? u.Email ?? "");
        decimal? remaining = c.Policy!.Status is PolicyStatus.Active or PolicyStatus.Expired
            ? await policies.GetRemainingSumInsuredAsync(c.PolicyId, c.ClaimId) : null;

        return new ClaimDetailsDto(
            ToListItem(c),
            new ClaimInput(c.MemberId, c.HospitalId, c.DiseaseId, c.ClaimType, c.AdmissionDate, c.DischargeDate, c.EnteredBillTotal, c.EnteredReceiptsTotal, c.ClaimedAmount),
            c.PolicyId, c.Policy.PolicyNumber, c.Policy.Plan?.PlanName ?? "", c.Policy.Status, remaining, c.EnteredReceiptsTotal, c.CustomerPays, c.EligibilityResult,
            c.LastAssessedOn, c.SubmittedOn, ClaimStates.IsEditable(c.Status), c.Status == ClaimStatus.Ready,
            c.BillItems.OrderBy(b => b.CategoryId).ThenBy(b => b.BillItemId).Select(b => new BillItemDto(
                b.BillItemId, b.Category?.Name ?? "", b.CategoryId, b.Category?.IsRoomOrIcu ?? false, b.NonPayableItem?.ItemName, b.Description, b.BillDate,
                b.Days, b.RatePerDay, b.BilledAmount, b.PayableAmount, b.DeductedAmount, b.DeductionReason)).ToList(),
            c.BillItems.Sum(b => b.BilledAmount),
            checklist.Select(x => new ChecklistRowDto(x.DocTypeId, x.DocumentType!.Name, x.IsMandatory,
                c.Documents.Where(d => d.DocTypeId == x.DocTypeId).Select(d => d.ToDto()).ToList())).ToList(),
            c.Documents.Where(d => checklist.All(x => x.DocTypeId != d.DocTypeId)).Select(d => d.ToDto()).ToList(),
            c.RuleResults.OrderBy(r => r.ResultId).Select(r => new RuleResultDto(r.RuleName, r.Passed, r.Severity, r.Message, r.ScoreImpact)).ToList(),
            c.StatusHistory.OrderBy(h => h.ChangedOn).Select(h => h.ToDto(names)).ToList(),
            s.MaxFileSizeMB);
    }
}
