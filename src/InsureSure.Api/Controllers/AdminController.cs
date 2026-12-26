using System.Text.Json;
using InsureSure.Api.Admin;
using InsureSure.Api.Contracts;
using InsureSure.Infrastructure.Data;
using InsureSure.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Api.Controllers;

[ApiController, Route("api/admin"), Authorize(Roles = AppRoles.Admin)]
public class AdminController(AdminTableService tables, AppDbContext db) : ControllerBase
{
    [HttpGet("tables")]
    public Task<IReadOnlyList<TableInfo>> Tables() => tables.ListAsync();

    [HttpGet("tables/{name}")]
    public Task<TablePage> Page(string name, string? q, int page = 1) => tables.PageAsync(name, q, page);

    [HttpGet("tables/{name}/{key}")]
    public Task<RowDto> Get(string name, string key) => tables.GetAsync(name, key);

    [HttpPost("tables/{name}")]
    public Task<RowDto> Create(string name, Dictionary<string, JsonElement> values) => tables.CreateAsync(name, values);

    [HttpPut("tables/{name}/{key}")]
    public Task<RowDto> Update(string name, string key, Dictionary<string, JsonElement> values) => tables.UpdateAsync(name, key, values);

    [HttpDelete("tables/{name}/{key}")]
    public async Task<IActionResult> Delete(string name, string key)
    {
        await tables.DeleteAsync(name, key);
        return NoContent();
    }

    [HttpGet("audit")]
    public Task<IReadOnlyList<AuditLogDto>> Audit(int take = 200) => AuditAsync(db, Math.Clamp(take, 1, 500));

    internal static async Task<IReadOnlyList<AuditLogDto>> AuditAsync(AppDbContext db, int take)
    {
        var logs = await db.AuditLogs.AsNoTracking().OrderByDescending(a => a.Timestamp).Take(take).ToListAsync();
        var ids = logs.Select(l => l.UserId).Where(i => i != null).Distinct().ToList();
        var names = await db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName ?? u.Email ?? u.Id);
        return logs.Select(l => new AuditLogDto(l.LogId, l.UserId != null && names.TryGetValue(l.UserId, out var n) ? n : null, l.Action, l.EntityName,
            l.EntityId, l.Timestamp, l.Details)).ToList();
    }
}
