using InsureSure.Core.Entities;
using InsureSure.Core.Interfaces;
using InsureSure.Infrastructure.Data;
using InsureSure.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace InsureSure.Infrastructure.Seed;

/// <summary>Idempotent seeder: reference data, staff users, demo personas, synthetic history.</summary>
public class DbSeeder
{
    public const int RandomSeed = 20261225;
    public const string AdminEmail = "admin@insuresure.test";
    public const string Officer1Email = "officer1@insuresure.test";
    public const string Officer2Email = "officer2@insuresure.test";

    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IFileStorageService _files;
    private readonly IConfiguration _config;
    private readonly ILogger<DbSeeder> _log;
    private readonly string _sampleDir;

    public DbSeeder(AppDbContext db, UserManager<ApplicationUser> users, IFileStorageService files, IConfiguration config,
        ILogger<DbSeeder> log, SeedOptions options)
    {
        _db = db;
        _users = users;
        _files = files;
        _config = config;
        _log = log;
        _sampleDir = options.SampleDocumentsDirectory;
    }

    public async Task SeedAsync()
    {
        await SeedReferenceDataAsync();

        var adminPassword = RequireSecret("Seed:AdminPassword");
        var officerPassword = RequireSecret("Seed:OfficerPassword");
        var customerPassword = RequireSecret("Seed:CustomerPassword");

        var helpers = new SeedHelpers(_db, _users, DateOnly.FromDateTime(DateTime.Today), new Random(RandomSeed));
        await helpers.LoadAsync();

        await helpers.EnsureUserAsync(AdminEmail, "System Administrator", AppRoles.Admin, adminPassword);
        var officers = new List<ApplicationUser>
        {
            await helpers.EnsureUserAsync(Officer1Email, "Kavya Menon (Verification Officer)", AppRoles.Officer, officerPassword),
            await helpers.EnsureUserAsync(Officer2Email, "Rahul Iyer (Verification Officer)", AppRoles.Officer, officerPassword),
        };

        await new DemoPersonaSeeder(helpers, _files, _sampleDir, _log).SeedAsync(customerPassword, officers);
        await new SyntheticDataGenerator(helpers, _log).GenerateAsync(officers);
    }

    private string RequireSecret(string key) =>
        _config[key] is { Length: > 0 } v
            ? v
            : throw new InvalidOperationException(
                $"Seed password '{key}' is not configured. Set it with: dotnet user-secrets set \"{key}\" \"<password>\" --project src/InsureSure.Api " +
                "(or copy appsettings.Development.json.example to appsettings.Development.json). See README.");

    private async Task SeedReferenceDataAsync()
    {
        if (!await _db.InsurancePlans.AnyAsync())
        {
            _db.InsurancePlans.AddRange(ReferenceData.Plans());
            await _db.SaveChangesAsync();
        }

        if (!await _db.PlanPremiumRates.AnyAsync())
        {
            _db.PlanPremiumRates.AddRange(ReferenceData.PremiumRates(await _db.InsurancePlans.ToListAsync()));
            await _db.SaveChangesAsync();
        }

        if (!await _db.Diseases.AnyAsync())
        {
            _db.Diseases.AddRange(ReferenceData.Diseases());
            await _db.SaveChangesAsync();
        }

        var diseaseIds = await _db.Diseases.ToDictionaryAsync(d => d.Icd10Code, d => d.DiseaseId);

        if (!await _db.PermanentExclusions.AnyAsync())
        {
            _db.PermanentExclusions.AddRange(ReferenceData.Exclusions(diseaseIds));
            await _db.SaveChangesAsync();
        }

        if (!await _db.PlanDiseaseRules.AnyAsync())
        {
            var plans = await _db.InsurancePlans.ToDictionaryAsync(p => p.PlanName, p => p.PlanId);
            _db.PlanDiseaseRules.AddRange(ReferenceData.PlanDiseaseRuleSpecs().Select(s => new PlanDiseaseRule
            {
                PlanId = plans[s.Plan], DiseaseId = diseaseIds[s.Icd], WaitingMonths = s.WaitingMonths, SubLimitAmount = s.SubLimit
            }));
            await _db.SaveChangesAsync();
        }

        if (!await _db.NonPayableItems.AnyAsync())
        {
            _db.NonPayableItems.AddRange(ReferenceData.NonPayableItems());
            await _db.SaveChangesAsync();
        }

        if (!await _db.BillCategories.AnyAsync())
        {
            _db.BillCategories.AddRange(ReferenceData.BillCategories());
            await _db.SaveChangesAsync();
        }

        if (!await _db.Hospitals.AnyAsync())
        {
            _db.Hospitals.AddRange(ReferenceData.Hospitals());
            await _db.SaveChangesAsync();
        }

        if (!await _db.DocumentTypes.AnyAsync())
        {
            _db.DocumentTypes.AddRange(ReferenceData.DocumentTypes());
            await _db.SaveChangesAsync();
        }

        if (!await _db.ClaimChecklist.AnyAsync())
        {
            var docs = await _db.DocumentTypes.ToDictionaryAsync(d => d.Name, d => d.DocTypeId);
            _db.ClaimChecklist.AddRange(ReferenceData.Checklist().Select(c => new ClaimChecklistItem
            {
                ClaimType = c.Type, DocTypeId = docs[c.Doc], IsMandatory = true
            }));
            await _db.SaveChangesAsync();
        }

        // Rule settings are merged key by key so new keys appear without overwriting admin edits.
        var existing = await _db.RuleSettings.Select(s => s.SettingKey).ToListAsync();
        var missing = ReferenceData.RuleSettings().Where(s => !existing.Contains(s.SettingKey)).ToList();
        if (missing.Count > 0)
        {
            _db.RuleSettings.AddRange(missing);
            await _db.SaveChangesAsync();
        }
    }
}

public class SeedOptions
{
    public string SampleDocumentsDirectory { get; set; } = string.Empty;
}
