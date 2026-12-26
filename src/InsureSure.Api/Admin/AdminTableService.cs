using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using InsureSure.Api.Infrastructure;
using InsureSure.Core.Entities;
using InsureSure.Core.Rules;
using InsureSure.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Api.Admin;

public enum FieldKind { Auto, Text, TextArea, Lookup }
public sealed record FieldDef(string Name, FieldKind Kind = FieldKind.Auto, bool InList = true, string? Help = null, string? Lookup = null);

public sealed record OptionDto(string Value, string Label);
public sealed record FieldSchema(string Name, string Label, string Editor, bool Required, bool Nullable, bool KeyField, bool InList, string? Help, IReadOnlyList<OptionDto> Options);
public sealed record TableInfo(string Name, string Title, string Description, int Rows);
public sealed record TableSchema(string Name, string Title, string Description, bool KeyGenerated, IReadOnlyList<FieldSchema> Fields);
public sealed record RowDto(string Key, Dictionary<string, string> Display, Dictionary<string, object?> Values);
public sealed record TablePage(TableSchema Schema, IReadOnlyList<RowDto> Rows, int Page, int Pages, int Total);

/// <summary>Definition of one admin table: fields, ordering and extra validation.</summary>
public abstract class TableDef
{
    public required string Name { get; init; }
    public required string Title { get; init; }
    public string Description { get; init; } = "";
    public required IReadOnlyList<FieldDef> Fields { get; init; }
    public abstract Type EntityType { get; }
}

public sealed class TableDef<T> : TableDef where T : class, new()
{
    public override Type EntityType => typeof(T);
    public Func<IEnumerable<T>, IEnumerable<T>>? Order { get; init; }
    public Func<AppDbContext, T, Task<string?>>? Validate { get; init; }
    public Func<T, string?>? CanDelete { get; init; }
}

/// <summary>
/// Metadata-driven create / read / update / delete for the reference and rule tables. Validation comes from entity DataAnnotations and
/// IValidatableObject plus each table's own rule; foreign-key and unique-index violations become friendly messages; every change is audited.
/// </summary>
public sealed class AdminTableService(AppDbContext db, CurrentUser current)
{
    private const int PageSize = 25;

    private static readonly HashSet<string> EngineKeys = typeof(RuleSettingKeys).GetFields()
        .Where(f => f.IsLiteral && f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue()!).ToHashSet();

    public static readonly IReadOnlyList<TableDef> Tables = new TableDef[]
    {
        new TableDef<InsurancePlan>
        {
            Name = "plans", Title = "Insurance plans",
            Description = "Plan terms used by premium quotes, eligibility and the payout engine. Percentages 0–100, waiting months 0–36, entry ages 0–100 with min ≤ max.",
            Fields = [new("PlanName", FieldKind.Text), new("PlanType"), new("MinEntryAge"), new("MaxEntryAge"), new("RoomRentPercent"), new("IcuRentPercent"),
                new("CoPayPercent"), new("Deductible"), new("InitialWaitingDays", InList: false), new("PedWaitingMonths"), new("DefaultSpecificWaitingMonths"),
                new("FloaterAdultLoadPercent", InList: false), new("FloaterChildLoadPercent", InList: false), new("IsActive")],
            Validate = async (db, e) => await db.InsurancePlans.AnyAsync(p => p.PlanName == e.PlanName && p.PlanId != e.PlanId) ? "Another plan already has this name." : null
        },
        new TableDef<PlanPremiumRate>
        {
            Name = "premium-rates", Title = "Premium rates", Description = "Annual premium by plan, age band and sum insured.",
            Fields = [new("PlanId", FieldKind.Lookup, Lookup: "Plan"), new("AgeFrom"), new("AgeTo"), new("SumInsured"), new("AnnualPremium")],
            Order = items => items.OrderBy(r => r.PlanId).ThenBy(r => r.SumInsured).ThenBy(r => r.AgeFrom),
            Validate = async (db, e) => await db.PlanPremiumRates.AnyAsync(r => r.PlanId == e.PlanId && r.SumInsured == e.SumInsured && r.RateId != e.RateId && r.AgeFrom <= e.AgeTo && e.AgeFrom <= r.AgeTo)
                ? "This age band overlaps another rate for the same plan and sum insured." : null
        },
        new TableDef<Disease>
        {
            Name = "diseases", Title = "Diseases", Description = "ICD-10 diagnoses with their waiting, day-care and injury flags.",
            Fields = [new("Name", FieldKind.Text), new("Icd10Code", FieldKind.Text), new("Category", FieldKind.Text), new("IsSpecificWaitingDisease"), new("IsDayCare"), new("IsAccidentCode")],
            Order = items => items.OrderBy(d => d.Icd10Code)
        },
        new TableDef<PlanDiseaseRule>
        {
            Name = "plan-disease-rules", Title = "Plan disease rules",
            Description = "Per-plan waiting period (0–36 months, blank = plan default) and sub-limit for a disease. One rule per plan and disease.",
            Fields = [new("PlanId", FieldKind.Lookup, Lookup: "Plan"), new("DiseaseId", FieldKind.Lookup, Lookup: "Disease"), new("WaitingMonths"), new("SubLimitAmount")],
            Validate = async (db, e) => await db.PlanDiseaseRules.AnyAsync(r => r.PlanId == e.PlanId && r.DiseaseId == e.DiseaseId && r.Id != e.Id) ? "A rule for this plan and disease already exists." : null
        },
        new TableDef<PermanentExclusion>
        {
            Name = "exclusions", Title = "Permanent exclusions", Description = "Claims for a linked disease are blocked as permanently excluded.",
            Fields = [new("Description", FieldKind.TextArea), new("DiseaseId", FieldKind.Lookup, Help: "Leave empty for a general exclusion without a diagnosis code.", Lookup: "Disease")]
        },
        new TableDef<NonPayableItem>
        {
            Name = "non-payable-items", Title = "Non-payable items", Description = "Items a customer can attach to a bill line; such lines pay nothing.",
            Fields = [new("ItemName", FieldKind.Text), new("Category", FieldKind.Text)], Order = items => items.OrderBy(i => i.Category).ThenBy(i => i.ItemName)
        },
        new TableDef<BillCategory>
        {
            Name = "bill-categories", Title = "Bill categories", Description = "Room / ICU caps, proportionate deduction and non-payable behaviour of each bill category.",
            Fields = [new("Name", FieldKind.Text), new("IsRoomRent"), new("IsIcu"), new("IsProportionateApplicable"), new("IsNonPayable")]
        },
        new TableDef<Hospital>
        {
            Name = "hospitals", Title = "Hospitals", Description = "Hospitals customers can choose on a claim; network hospitals are marked.",
            Fields = [new("Name", FieldKind.Text), new("City", FieldKind.Text), new("IsNetwork"), new("StandardRoomRate")], Order = items => items.OrderBy(h => h.City).ThenBy(h => h.Name)
        },
        new TableDef<DocumentType>
        {
            Name = "document-types", Title = "Document types", Description = "Kinds of documents a customer can upload.", Fields = [new("Name", FieldKind.Text)]
        },
        new TableDef<ClaimChecklistItem>
        {
            Name = "checklist", Title = "Claim checklist", Description = "Documents required for each claim type. Missing mandatory documents cost −20 each.",
            Fields = [new("ClaimType"), new("DocTypeId", FieldKind.Lookup, Lookup: "DocumentType"), new("IsMandatory")],
            Order = items => items.OrderBy(c => c.ClaimType).ThenBy(c => c.DocTypeId),
            Validate = async (db, e) => await db.ClaimChecklist.AnyAsync(c => c.ClaimType == e.ClaimType && c.DocTypeId == e.DocTypeId && c.Id != e.Id)
                ? "This document is already on the checklist for that claim type." : null
        },
        new TableDef<RuleSetting>
        {
            Name = "rule-settings", Title = "Rule settings",
            Description = "Every business number used by the rule engine. Penalties are negative integers. Keys used by the engine cannot be deleted.",
            Fields = [new("SettingValue", FieldKind.Text), new("DataType"), new("Description", FieldKind.TextArea)],
            Validate = (_, e) => Task.FromResult(EngineKeys.Contains(e.SettingKey) && e.SettingKey.EndsWith("Penalty", StringComparison.Ordinal) && (!int.TryParse(e.SettingValue, out var p) || p > 0)
                ? "Penalties must be zero or negative integers (e.g. -20)." : null),
            CanDelete = e => EngineKeys.Contains(e.SettingKey) ? $"{e.SettingKey} is used by the rule engine and cannot be deleted; change its value instead." : null
        },
    };

    public static TableDef Find(string name) => Tables.FirstOrDefault(t => t.Name == name) ?? throw new NotFoundException($"Unknown table '{name}'.");

    public async Task<IReadOnlyList<TableInfo>> ListAsync()
    {
        var list = new List<TableInfo>();
        foreach (var t in Tables) list.Add(new TableInfo(t.Name, t.Title, t.Description, await (Task<int>)Invoke(nameof(CountAsync), t)));
        return list;
    }

    public Task<TablePage> PageAsync(string name, string? q, int page) => (Task<TablePage>)Invoke(nameof(PageCoreAsync), Find(name), q, page);
    public Task<RowDto> GetAsync(string name, string key) => (Task<RowDto>)Invoke(nameof(GetCoreAsync), Find(name), key);
    public Task<RowDto> CreateAsync(string name, Dictionary<string, JsonElement> values) => (Task<RowDto>)Invoke(nameof(SaveCoreAsync), Find(name), null, values);
    public Task<RowDto> UpdateAsync(string name, string key, Dictionary<string, JsonElement> values) => (Task<RowDto>)Invoke(nameof(SaveCoreAsync), Find(name), key, values);
    public Task DeleteAsync(string name, string key) => (Task)Invoke(nameof(DeleteCoreAsync), Find(name), key);

    private object Invoke(string method, TableDef def, params object?[] args) =>
        GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.MakeGenericMethod(def.EntityType).Invoke(this, new object?[] { def }.Concat(args).ToArray())!;

    // ---------- generic implementations ----------
    private async Task<int> CountAsync<T>(TableDef def) where T : class, new() => await db.Set<T>().CountAsync();

    private async Task<TablePage> PageCoreAsync<T>(TableDef def, string? q, int page) where T : class, new()
    {
        var t = (TableDef<T>)def;
        var schema = await SchemaAsync<T>(t);
        IEnumerable<T> items = await db.Set<T>().AsNoTracking().ToListAsync();
        items = t.Order?.Invoke(items) ?? items.OrderBy(KeyOf);
        var rows = items.Select(e => ToRow(e, schema)).ToList();
        if (!string.IsNullOrWhiteSpace(q))
            rows = rows.Where(r => r.Display.Values.Any(v => v.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase))).ToList();
        var pages = Math.Max(1, (int)Math.Ceiling(rows.Count / (double)PageSize));
        page = Math.Clamp(page, 1, pages);
        return new TablePage(schema, rows.Skip((page - 1) * PageSize).Take(PageSize).ToList(), page, pages, rows.Count);
    }

    private async Task<RowDto> GetCoreAsync<T>(TableDef def, string key) where T : class, new()
    {
        var schema = await SchemaAsync<T>((TableDef<T>)def);
        return ToRow(await FindAsync<T>(key), schema);
    }

    private async Task<RowDto> SaveCoreAsync<T>(TableDef def, string? key, Dictionary<string, JsonElement> values) where T : class, new()
    {
        var t = (TableDef<T>)def;
        var isNew = key == null;
        var entity = isNew ? new T() : await FindAsync<T>(key!);
        var keyProp = KeyProperty<T>();
        var allowed = t.Fields.Select(f => f.Name).ToHashSet();
        if (isNew && !KeyGenerated<T>()) allowed.Add(keyProp.Name);

        var errors = new List<string>();
        foreach (var (name, json) in values)
        {
            if (!allowed.Contains(name)) continue; // only declared fields are bindable (no over-posting)
            var prop = Prop<T>(name);
            try { prop.SetValue(entity, Convert(json, prop.PropertyType)); }
            catch (FormatException) { errors.Add($"{Label(prop)}: enter a valid value."); }
        }
        if (errors.Count == 0)
        {
            var results = new List<ValidationResult>();
            if (!Validator.TryValidateObject(entity, new ValidationContext(entity), results, validateAllProperties: true))
                errors.AddRange(results.Select(r => r.ErrorMessage ?? "Invalid value."));
        }
        if (errors.Count == 0 && t.Validate != null && await t.Validate(db, entity) is { } extra) errors.Add(extra);
        if (errors.Count > 0) throw new BadRequestException(errors);

        if (isNew) db.Set<T>().Add(entity);
        await SaveAsync();
        Audit(isNew ? "Create" : "Update", t, entity);
        await db.SaveChangesAsync();
        return ToRow(entity, await SchemaAsync(t));
    }

    private async Task DeleteCoreAsync<T>(TableDef def, string key) where T : class, new()
    {
        var t = (TableDef<T>)def;
        var entity = await FindAsync<T>(key);
        if (t.CanDelete?.Invoke(entity) is { } blocked) throw new BadRequestException(blocked);
        db.Set<T>().Remove(entity);
        await SaveAsync();
        Audit("Delete", t, entity);
        await db.SaveChangesAsync();
    }

    // ---------- helpers ----------
    private async Task SaveAsync()
    {
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            foreach (var e in db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Deleted or EntityState.Modified).ToList())
                e.State = e.State == EntityState.Added ? EntityState.Detached : EntityState.Unchanged;
            throw new BadRequestException((ex.InnerException as SqlException)?.Number switch
            {
                547 => "This record is used by other data (for example plans, policies or claims) and cannot be removed or changed this way.",
                2601 or 2627 => "A record with the same unique value already exists.",
                _ => "The change could not be saved: " + (ex.InnerException?.Message ?? ex.Message)
            });
        }
    }

    private void Audit<T>(string action, TableDef<T> t, T entity) where T : class, new()
    {
        var details = string.Join("; ", t.Fields.Select(f => $"{f.Name}={Format(Prop<T>(f.Name).GetValue(entity))}"));
        db.AuditLogs.Add(new AuditLog
        {
            UserId = current.Id, Action = action, EntityName = typeof(T).Name, EntityId = Format(KeyOf(entity)),
            Timestamp = DateTime.Now, Details = details.Length > 2000 ? details[..2000] : details
        });
    }

    private async Task<T> FindAsync<T>(string key) where T : class, new()
    {
        object k = KeyGenerated<T>() ? (int.TryParse(key, out var i) ? i : -1) : key;
        return await db.Set<T>().FindAsync(k) ?? throw new NotFoundException("Record not found.");
    }

    private PropertyInfo KeyProperty<T>() => Prop<T>(db.Model.FindEntityType(typeof(T))!.FindPrimaryKey()!.Properties[0].Name);
    private bool KeyGenerated<T>() => KeyProperty<T>().PropertyType == typeof(int) || KeyProperty<T>().PropertyType == typeof(long);
    private object KeyOf<T>(T e) => KeyProperty<T>().GetValue(e)!;
    private static PropertyInfo Prop<T>(string name) => typeof(T).GetProperty(name) ?? throw new InvalidOperationException($"{typeof(T).Name}.{name} not found");
    private static string Label(PropertyInfo p) => p.GetCustomAttribute<DisplayAttribute>()?.Name ?? Regex.Replace(p.Name, "(?<=[a-z])(?=[A-Z])", " ");

    private async Task<TableSchema> SchemaAsync<T>(TableDef<T> t) where T : class, new()
    {
        var fields = new List<FieldSchema>();
        var keyProp = KeyProperty<T>();
        if (!KeyGenerated<T>()) fields.Add(Describe(keyProp, new FieldDef(keyProp.Name, FieldKind.Text), new List<OptionDto>(), keyField: true));
        foreach (var f in t.Fields.Where(f => f.Name != keyProp.Name))
            fields.Add(Describe(Prop<T>(f.Name), f, f.Lookup == null ? null : await LookupAsync(f.Lookup), keyField: false));
        return new TableSchema(t.Name, t.Title, t.Description, KeyGenerated<T>(), fields);
    }

    private static FieldSchema Describe(PropertyInfo p, FieldDef f, List<OptionDto>? lookup, bool keyField)
    {
        var type = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
        var nullable = Nullable.GetUnderlyingType(p.PropertyType) != null || (!p.PropertyType.IsValueType && p.GetCustomAttribute<RequiredAttribute>() == null);
        var editor = f.Kind switch
        {
            FieldKind.Lookup => "select",
            FieldKind.TextArea => "textarea",
            FieldKind.Text => "text",
            _ when type == typeof(bool) => "checkbox",
            _ when type.IsEnum => "select",
            _ when type == typeof(int) || type == typeof(long) => "number",
            _ when type == typeof(decimal) => "decimal",
            _ when type == typeof(DateOnly) => "date",
            _ => "text"
        };
        var options = lookup ?? (type.IsEnum ? Enum.GetNames(type).Select(n => new OptionDto(n, Regex.Replace(n, "(?<=[a-z])(?=[A-Z])", " "))).ToList() : new List<OptionDto>());
        return new FieldSchema(f.Name, Label(p), editor, !nullable && type != typeof(bool), nullable, keyField, keyField || f.InList, f.Help, options);
    }

    private async Task<List<OptionDto>> LookupAsync(string lookup) => lookup switch
    {
        "Plan" => await db.InsurancePlans.AsNoTracking().OrderBy(p => p.PlanName).Select(p => new OptionDto(p.PlanId.ToString(), p.PlanName)).ToListAsync(),
        "Disease" => await db.Diseases.AsNoTracking().OrderBy(d => d.Name).Select(d => new OptionDto(d.DiseaseId.ToString(), d.Name + " (" + d.Icd10Code + ")")).ToListAsync(),
        "DocumentType" => await db.DocumentTypes.AsNoTracking().OrderBy(d => d.Name).Select(d => new OptionDto(d.DocTypeId.ToString(), d.Name)).ToListAsync(),
        _ => throw new InvalidOperationException($"Unknown lookup {lookup}")
    };

    private RowDto ToRow<T>(T e, TableSchema schema)
    {
        var display = new Dictionary<string, string>();
        var values = new Dictionary<string, object?>();
        foreach (var f in schema.Fields)
        {
            var v = Prop<T>(f.Name).GetValue(e);
            values[f.Name] = v is Enum ? v.ToString() : v;
            display[f.Name] = Display(v, f.Options);
        }
        return new RowDto(Format(KeyOf(e))!, display, values);
    }

    private static string? Format(object? v) => v switch
    {
        null => null,
        bool b => b ? "true" : "false",
        decimal d => d.ToString("0.##", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString()
    };

    private static string Display(object? v, IReadOnlyList<OptionDto> options)
    {
        if (v == null) return "—";
        if (options.Count > 0) return options.FirstOrDefault(o => o.Value == Format(v))?.Label ?? Format(v) ?? "—";
        return v switch
        {
            bool b => b ? "Yes" : "No",
            decimal d => d.ToString("#,##,##0.##", CultureInfo.GetCultureInfo("en-IN")),
            _ => Format(v) ?? "—"
        };
    }

    private static object? Convert(JsonElement json, Type target)
    {
        var underlying = Nullable.GetUnderlyingType(target);
        var type = underlying ?? target;
        var isNullable = underlying != null || !target.IsValueType;
        if (json.ValueKind == JsonValueKind.Null || (json.ValueKind == JsonValueKind.String && json.GetString() == "" && type != typeof(string)))
        {
            if (isNullable) return null;
            throw new FormatException();
        }
        string raw = json.ValueKind == JsonValueKind.String ? json.GetString()! : json.GetRawText();
        // Blank text becomes null, so [Required] reports it and optional fields store nothing.
        if (type == typeof(string)) return raw.Trim() is { Length: > 0 } s ? s : null;
        if (type == typeof(bool)) return json.ValueKind is JsonValueKind.True or JsonValueKind.False ? json.GetBoolean() : bool.Parse(raw);
        if (type == typeof(int)) return int.Parse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture);
        if (type == typeof(long)) return long.Parse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture);
        if (type == typeof(decimal)) return decimal.Parse(raw, NumberStyles.Number, CultureInfo.InvariantCulture);
        if (type == typeof(DateOnly)) return DateOnly.Parse(raw, CultureInfo.InvariantCulture);
        if (type.IsEnum) return Enum.TryParse(type, raw, ignoreCase: false, out var ev) && Enum.IsDefined(type, ev!) ? ev : throw new FormatException();
        throw new FormatException();
    }
}
