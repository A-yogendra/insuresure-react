using InsureSure.Core.Interfaces;
using InsureSure.Core.Rules;
using InsureSure.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Infrastructure.Services;

/// <summary>Reads RuleSettings fresh per request scope so admin edits take effect immediately.</summary>
public class RuleSettingsProvider : IRuleSettingsProvider
{
    private readonly AppDbContext _db;
    private RuleSettingsSnapshot? _snapshot;

    public RuleSettingsProvider(AppDbContext db) => _db = db;

    public async Task<RuleSettingsSnapshot> GetAsync() =>
        _snapshot ??= new RuleSettingsSnapshot(await _db.RuleSettings.AsNoTracking().ToDictionaryAsync(s => s.SettingKey, s => s.SettingValue));
}
