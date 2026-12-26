using InsureSure.Api.Contracts;
using InsureSure.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Api.Controllers;

[ApiController, Route("api/lookups"), Authorize]
public class LookupsController(AppDbContext db) : ControllerBase
{
    /// <summary>Diagnoses. conditions=true leaves out injury codes (for declaring pre-existing conditions).</summary>
    [HttpGet("diseases")]
    public async Task<IEnumerable<Option>> Diseases(bool conditions = false) =>
        await db.Diseases.AsNoTracking().Where(d => !conditions || !d.IsAccidentCode)
            .OrderBy(d => d.Category == "Chronic" ? 0 : 1).ThenBy(d => d.Category).ThenBy(d => d.Name)
            .Select(d => new Option(d.DiseaseId, d.Name + " (" + d.Icd10Code + ")", d.Category ?? "Other")).ToListAsync();

    [HttpGet("hospitals")]
    public async Task<IEnumerable<HospitalDto>> Hospitals() =>
        await db.Hospitals.AsNoTracking().OrderBy(h => h.City).ThenBy(h => h.Name)
            .Select(h => new HospitalDto(h.HospitalId, h.Name, h.City, h.IsNetwork, h.StandardRoomRate)).ToListAsync();

    [HttpGet("bill-categories")]
    public async Task<IEnumerable<BillCategoryDto>> BillCategories() =>
        await db.BillCategories.AsNoTracking().OrderBy(c => c.CategoryId)
            .Select(c => new BillCategoryDto(c.CategoryId, c.Name, c.IsRoomRent || c.IsIcu, c.IsNonPayable)).ToListAsync();

    [HttpGet("non-payable-items")]
    public async Task<IEnumerable<Option>> NonPayableItems() =>
        await db.NonPayableItems.AsNoTracking().OrderBy(n => n.Category).ThenBy(n => n.ItemName)
            .Select(n => new Option(n.ItemId, n.ItemName, n.Category)).ToListAsync();

    [HttpGet("document-types")]
    public async Task<IEnumerable<Option>> DocumentTypes() =>
        await db.DocumentTypes.AsNoTracking().OrderBy(d => d.Name).Select(d => new Option(d.DocTypeId, d.Name, null)).ToListAsync();
}
