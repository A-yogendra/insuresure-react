using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Policies;
using InsureSure.Core.Rules;
using InsureSure.Infrastructure.Data;
using InsureSure.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Infrastructure.Seed;

public record SeedMember(string FullName, DateOnly DateOfBirth, Gender Gender, Relationship Relationship, string[]? ConditionIcds = null, int JoinsAtRow = 0);

public record SeedLine(string Category, string Description, decimal Billed, int? Days = null, decimal? Rate = null, int DayOffset = 0, string? NonPayableItem = null);

/// <summary>Shared look-ups and builders used by the persona and synthetic seeders.</summary>
public class SeedHelpers
{
    public AppDbContext Db { get; }
    public UserManager<ApplicationUser> Users { get; }
    public DateOnly Today { get; }
    public Random Rng { get; }

    public Dictionary<string, InsurancePlan> Plans { get; private set; } = new();
    public List<PlanPremiumRate> Rates { get; private set; } = new();
    public Dictionary<string, Disease> DiseaseByIcd { get; private set; } = new();
    public Dictionary<string, BillCategory> Categories { get; private set; } = new();
    public Dictionary<string, DocumentType> DocTypes { get; private set; } = new();
    public Dictionary<string, NonPayableItem> NonPayables { get; private set; } = new();
    public List<Hospital> Hospitals { get; private set; } = new();
    public RuleSettingsSnapshot Settings { get; private set; } = null!;

    public SeedHelpers(AppDbContext db, UserManager<ApplicationUser> users, DateOnly today, Random rng)
    {
        Db = db;
        Users = users;
        Today = today;
        Rng = rng;
    }

    public async Task LoadAsync()
    {
        Plans = await Db.InsurancePlans.ToDictionaryAsync(p => p.PlanName);
        Rates = await Db.PlanPremiumRates.ToListAsync();
        DiseaseByIcd = await Db.Diseases.ToDictionaryAsync(d => d.Icd10Code);
        Categories = await Db.BillCategories.ToDictionaryAsync(c => c.Name);
        DocTypes = await Db.DocumentTypes.ToDictionaryAsync(d => d.Name);
        NonPayables = (await Db.NonPayableItems.ToListAsync()).GroupBy(n => n.ItemName).ToDictionary(g => g.Key, g => g.First());
        Hospitals = await Db.Hospitals.OrderBy(h => h.HospitalId).ToListAsync();
        Settings = new RuleSettingsSnapshot(await Db.RuleSettings.ToDictionaryAsync(s => s.SettingKey, s => s.SettingValue));
    }

    public async Task<ApplicationUser> EnsureUserAsync(string email, string displayName, string role, string? password)
    {
        var user = await Users.FindByEmailAsync(email);
        if (user == null)
        {
            user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = displayName };
            var result = password == null ? await Users.CreateAsync(user) : await Users.CreateAsync(user, password);
            if (!result.Succeeded)
                throw new InvalidOperationException($"Could not create seed user {email}: {string.Join("; ", result.Errors.Select(e => e.Description))}");
        }
        if (!await Users.IsInRoleAsync(user, role)) await Users.AddToRoleAsync(user, role);
        return user;
    }

    public Customer NewCustomer(ApplicationUser user, string name, DateOnly dob, Gender gender, string city, string phone) => new()
    {
        UserId = user.Id, FullName = name, DateOfBirth = dob, Gender = gender, Email = user.Email!, Phone = phone,
        AddressLine = $"{Rng.Next(1, 400)}, {Pick(new[] { "MG Road", "Station Road", "Lake View Colony", "Temple Street", "Park Avenue", "Gandhi Nagar" })}",
        City = city, CreatedOn = DateTime.Today.AddDays(-Rng.Next(30, 60))
    };

    /// <summary>Creates a renewal chain of policy-year rows with members, conditions and payments.</summary>
    /// <param name="paidRows">Number of paid, consecutive policy years starting at <paramref name="firstStart"/>.</param>
    /// <param name="lapsedRenewal">Adds an unpaid renewal row with status Lapsed after the last paid row.</param>
    public List<Policy> CreatePolicyChain(Customer customer, InsurancePlan plan, decimal sumInsured, DateOnly firstStart, int paidRows,
        IReadOnlyList<SeedMember> members, bool lapsedRenewal = false)
    {
        var rows = new List<Policy>();
        Policy? previous = null;
        var totalRows = paidRows + (lapsedRenewal ? 1 : 0);
        for (var i = 0; i < totalRows; i++)
        {
            var start = firstStart.AddYears(i);
            var end = RenewalCalculator.EndFor(start);
            var isLapsedRow = lapsedRenewal && i == totalRows - 1;
            var rowMembers = members.Where(m => m.JoinsAtRow <= i).ToList();
            var quote = PremiumCalculator.Quote(plan, Rates, sumInsured,
                rowMembers.Select(m => new QuoteMember(m.FullName, m.DateOfBirth, m.Relationship)).ToList(), start,
                Settings.FloaterMaxAdults, Settings.FloaterMaxChildren, checkEntryAge: i == 0);
            if (!quote.IsValid) throw new InvalidOperationException($"Seed quote failed for {customer.FullName}: {string.Join("; ", quote.Errors)}");

            var policy = new Policy
            {
                PolicyNumber = ReferenceNumbers.Policy(start, Rng),
                Customer = customer,
                Plan = plan,
                PreviousPolicy = previous,
                SumInsured = sumInsured,
                FirstInceptionDate = firstStart,
                StartDate = start,
                EndDate = end,
                PremiumAmount = quote.AnnualPremium,
                Status = isLapsedRow ? PolicyStatus.Lapsed : end < Today ? PolicyStatus.Expired : PolicyStatus.Active
            };

            foreach (var m in rowMembers)
            {
                var joined = firstStart.AddYears(m.JoinsAtRow);
                var member = new PolicyMember
                {
                    Policy = policy, FullName = m.FullName, DateOfBirth = m.DateOfBirth, Gender = m.Gender, Relationship = m.Relationship, JoinedDate = joined
                };
                foreach (var icd in m.ConditionIcds ?? Array.Empty<string>())
                {
                    member.Conditions.Add(new MemberCondition { Member = member, Disease = DiseaseByIcd[icd], DeclaredOn = joined });
                }
                policy.Members.Add(member);
            }

            if (!isLapsedRow)
            {
                policy.Payments.Add(new PremiumPayment
                {
                    Policy = policy, Amount = quote.AnnualPremium,
                    PaidOn = (i == 0 ? start : start.AddDays(-Rng.Next(1, 20))).ToDateTime(new TimeOnly(10 + Rng.Next(0, 8), Rng.Next(0, 60))),
                    Mode = Pick(new[] { PaymentMode.UPI, PaymentMode.Card, PaymentMode.NetBanking }),
                    Status = PaymentStatus.Success, TransactionRef = ReferenceNumbers.Transaction(Rng)
                });
            }

            Db.Policies.Add(policy);
            rows.Add(policy);
            previous = policy;
        }
        return rows;
    }

    public List<ClaimBillItem> BuildLines(DateOnly admission, IEnumerable<SeedLine> lines) => lines.Select(l => new ClaimBillItem
    {
        Category = Categories[l.Category],
        Description = l.Description,
        BillDate = admission.AddDays(l.DayOffset),
        Days = l.Days,
        RatePerDay = l.Rate,
        BilledAmount = l.Billed,
        PayableAmount = 0,
        DeductedAmount = 0,
        NonPayableItem = l.NonPayableItem == null ? null : NonPayables[l.NonPayableItem]
    }).ToList();

    public T Pick<T>(IReadOnlyList<T> items) => items[Rng.Next(items.Count)];
}
