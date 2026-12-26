using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace InsureSure.Infrastructure.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<InsurancePlan> InsurancePlans => Set<InsurancePlan>();
    public DbSet<PlanPremiumRate> PlanPremiumRates => Set<PlanPremiumRate>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<PolicyMember> PolicyMembers => Set<PolicyMember>();
    public DbSet<MemberCondition> MemberConditions => Set<MemberCondition>();
    public DbSet<PremiumPayment> PremiumPayments => Set<PremiumPayment>();
    public DbSet<Disease> Diseases => Set<Disease>();
    public DbSet<PlanDiseaseRule> PlanDiseaseRules => Set<PlanDiseaseRule>();
    public DbSet<PermanentExclusion> PermanentExclusions => Set<PermanentExclusion>();
    public DbSet<NonPayableItem> NonPayableItems => Set<NonPayableItem>();
    public DbSet<BillCategory> BillCategories => Set<BillCategory>();
    public DbSet<Hospital> Hospitals => Set<Hospital>();
    public DbSet<DocumentType> DocumentTypes => Set<DocumentType>();
    public DbSet<ClaimChecklistItem> ClaimChecklist => Set<ClaimChecklistItem>();
    public DbSet<RuleSetting> RuleSettings => Set<RuleSetting>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<ClaimBillItem> ClaimBillItems => Set<ClaimBillItem>();
    public DbSet<ClaimDocument> ClaimDocuments => Set<ClaimDocument>();
    public DbSet<RuleEvaluationResult> RuleEvaluationResults => Set<RuleEvaluationResult>();
    public DbSet<ClaimStatusHistory> ClaimStatusHistory => Set<ClaimStatusHistory>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // Money: decimal(18,2) everywhere unless a property overrides it (percentages).
        b.Properties<decimal>().HavePrecision(18, 2);

        // Enums are stored as strings.
        b.Properties<PlanType>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<PolicyStatus>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<Relationship>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<Gender>().HaveConversion<string>().HaveMaxLength(10);
        b.Properties<PaymentMode>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<PaymentStatus>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<ClaimType>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<EligibilityResult>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<ScoreBand>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<ClaimStatus>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<QualityStatus>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<RuleSeverity>().HaveConversion<string>().HaveMaxLength(10);
        b.Properties<SettingDataType>().HaveConversion<string>().HaveMaxLength(10);
    }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        base.OnModelCreating(mb);

        // ---------- A. Users and policies ----------
        mb.Entity<Customer>(e =>
        {
            e.ToTable("Customers");
            e.HasKey(x => x.CustomerId);
            e.Property(x => x.UserId).HasMaxLength(450);
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasOne<ApplicationUser>().WithOne().HasForeignKey<Customer>(x => x.UserId);
            e.Property(x => x.DateOfBirth).HasColumnType("date");
            e.Property(x => x.CreatedOn).HasColumnType("datetime2");
        });

        mb.Entity<InsurancePlan>(e =>
        {
            e.ToTable("InsurancePlans");
            e.HasKey(x => x.PlanId);
            e.Property(x => x.RoomRentPercent).HasPrecision(5, 2);
            e.Property(x => x.IcuRentPercent).HasPrecision(5, 2);
            e.Property(x => x.CoPayPercent).HasPrecision(5, 2);
            e.Property(x => x.FloaterAdultLoadPercent).HasPrecision(5, 2);
            e.Property(x => x.FloaterChildLoadPercent).HasPrecision(5, 2);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_InsurancePlans_EntryAges", "[MinEntryAge] >= 0 AND [MaxEntryAge] <= 100 AND [MinEntryAge] <= [MaxEntryAge]");
                t.HasCheckConstraint("CK_InsurancePlans_WaitingMonths", "[PedWaitingMonths] BETWEEN 0 AND 36 AND [DefaultSpecificWaitingMonths] BETWEEN 0 AND 36");
                t.HasCheckConstraint("CK_InsurancePlans_Percents",
                    "[RoomRentPercent] BETWEEN 0 AND 100 AND [IcuRentPercent] BETWEEN 0 AND 100 AND [CoPayPercent] BETWEEN 0 AND 100 " +
                    "AND [FloaterAdultLoadPercent] BETWEEN 0 AND 100 AND [FloaterChildLoadPercent] BETWEEN 0 AND 100");
            });
        });

        mb.Entity<PlanPremiumRate>(e =>
        {
            e.ToTable("PlanPremiumRates");
            e.HasKey(x => x.RateId);
            e.HasOne(x => x.Plan).WithMany(p => p.PremiumRates).HasForeignKey(x => x.PlanId);
        });

        mb.Entity<Policy>(e =>
        {
            e.ToTable("Policies");
            e.HasKey(x => x.PolicyId);
            e.HasIndex(x => x.PolicyNumber).IsUnique();
            e.HasOne(x => x.Customer).WithMany(c => c.Policies).HasForeignKey(x => x.CustomerId);
            e.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId);
            e.HasOne(x => x.PreviousPolicy).WithMany().HasForeignKey(x => x.PreviousPolicyId);
            // A policy can be renewed only once.
            e.HasIndex(x => x.PreviousPolicyId).IsUnique().HasFilter("[PreviousPolicyId] IS NOT NULL");
            e.Property(x => x.FirstInceptionDate).HasColumnType("date");
            e.Property(x => x.StartDate).HasColumnType("date");
            e.Property(x => x.EndDate).HasColumnType("date");
        });

        mb.Entity<PolicyMember>(e =>
        {
            e.ToTable("PolicyMembers");
            e.HasKey(x => x.MemberId);
            e.HasOne(x => x.Policy).WithMany(p => p.Members).HasForeignKey(x => x.PolicyId);
            e.Property(x => x.DateOfBirth).HasColumnType("date");
            e.Property(x => x.JoinedDate).HasColumnType("date");
        });

        mb.Entity<MemberCondition>(e =>
        {
            e.ToTable("MemberConditions");
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Member).WithMany(m => m.Conditions).HasForeignKey(x => x.MemberId);
            e.HasOne(x => x.Disease).WithMany().HasForeignKey(x => x.DiseaseId);
            e.HasIndex(x => new { x.MemberId, x.DiseaseId }).IsUnique();
            e.Property(x => x.DeclaredOn).HasColumnType("date");
        });

        mb.Entity<PremiumPayment>(e =>
        {
            e.ToTable("PremiumPayments");
            e.HasKey(x => x.PaymentId);
            e.HasOne(x => x.Policy).WithMany(p => p.Payments).HasForeignKey(x => x.PolicyId);
            e.Property(x => x.PaidOn).HasColumnType("datetime2");
        });

        // ---------- B. Reference and rule data ----------
        mb.Entity<Disease>(e =>
        {
            e.ToTable("Diseases");
            e.HasKey(x => x.DiseaseId);
            e.Ignore(x => x.Display);
            e.HasIndex(x => x.Icd10Code);
        });

        mb.Entity<PlanDiseaseRule>(e =>
        {
            e.ToTable("PlanDiseaseRules", t =>
                t.HasCheckConstraint("CK_PlanDiseaseRules_WaitingMonths", "[WaitingMonths] IS NULL OR [WaitingMonths] BETWEEN 0 AND 36"));
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Plan).WithMany(p => p.DiseaseRules).HasForeignKey(x => x.PlanId);
            e.HasOne(x => x.Disease).WithMany().HasForeignKey(x => x.DiseaseId);
            e.HasIndex(x => new { x.PlanId, x.DiseaseId }).IsUnique();
        });

        mb.Entity<PermanentExclusion>(e =>
        {
            e.ToTable("PermanentExclusions");
            e.HasKey(x => x.ExclusionId);
            e.HasOne(x => x.Disease).WithMany().HasForeignKey(x => x.DiseaseId).IsRequired(false);
        });

        mb.Entity<NonPayableItem>(e =>
        {
            e.ToTable("NonPayableItems");
            e.HasKey(x => x.ItemId);
        });

        mb.Entity<BillCategory>(e =>
        {
            e.ToTable("BillCategories");
            e.HasKey(x => x.CategoryId);
            e.Ignore(x => x.IsRoomOrIcu);
            e.HasIndex(x => x.Name).IsUnique();
        });

        mb.Entity<Hospital>(e =>
        {
            e.ToTable("Hospitals");
            e.HasKey(x => x.HospitalId);
        });

        mb.Entity<DocumentType>(e =>
        {
            e.ToTable("DocumentTypes");
            e.HasKey(x => x.DocTypeId);
            e.HasIndex(x => x.Name).IsUnique();
        });

        mb.Entity<ClaimChecklistItem>(e =>
        {
            e.ToTable("ClaimChecklist");
            e.HasKey(x => x.Id);
            e.HasOne(x => x.DocumentType).WithMany().HasForeignKey(x => x.DocTypeId);
            e.HasIndex(x => new { x.ClaimType, x.DocTypeId }).IsUnique();
        });

        mb.Entity<RuleSetting>(e =>
        {
            e.ToTable("RuleSettings");
            e.HasKey(x => x.SettingKey);
        });

        // ---------- C. Claims ----------
        mb.Entity<Claim>(e =>
        {
            e.ToTable("Claims");
            e.HasKey(x => x.ClaimId);
            e.HasIndex(x => x.ClaimNumber).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasOne(x => x.Policy).WithMany(p => p.Claims).HasForeignKey(x => x.PolicyId);
            e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId);
            e.HasOne(x => x.Hospital).WithMany().HasForeignKey(x => x.HospitalId);
            e.HasOne(x => x.Disease).WithMany().HasForeignKey(x => x.DiseaseId);
            e.Property(x => x.AssignedOfficerId).HasMaxLength(450);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AssignedOfficerId).IsRequired(false);
            // datetime2 so the 24-hour minimum-stay rule can be tested.
            e.Property(x => x.AdmissionDate).HasColumnType("datetime2");
            e.Property(x => x.DischargeDate).HasColumnType("datetime2");
            e.Property(x => x.CreatedOn).HasColumnType("datetime2");
            e.Property(x => x.LastAssessedOn).HasColumnType("datetime2");
            e.Property(x => x.SubmittedOn).HasColumnType("datetime2");
        });

        mb.Entity<ClaimBillItem>(e =>
        {
            e.ToTable("ClaimBillItems", t =>
            {
                t.HasCheckConstraint("CK_ClaimBillItems_BilledAmount", "[BilledAmount] >= 0");
                // Room/ICU rows must carry Days > 0 and RatePerDay > 0. Whether a row is a room/ICU row
                // depends on its BillCategory, so the "required" half is enforced by the application;
                // the database guarantees that any Days/RatePerDay present are positive.
                t.HasCheckConstraint("CK_ClaimBillItems_DaysRate", "([Days] IS NULL OR [Days] > 0) AND ([RatePerDay] IS NULL OR [RatePerDay] > 0)");
            });
            e.HasKey(x => x.BillItemId);
            e.HasOne(x => x.Claim).WithMany(c => c.BillItems).HasForeignKey(x => x.ClaimId);
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId);
            e.HasOne(x => x.NonPayableItem).WithMany().HasForeignKey(x => x.NonPayableItemId).IsRequired(false);
            e.Property(x => x.BillDate).HasColumnType("date");
        });

        mb.Entity<ClaimDocument>(e =>
        {
            e.ToTable("ClaimDocuments");
            e.HasKey(x => x.DocumentId);
            e.HasOne(x => x.Claim).WithMany(c => c.Documents).HasForeignKey(x => x.ClaimId);
            e.HasOne(x => x.DocumentType).WithMany().HasForeignKey(x => x.DocTypeId);
            e.HasIndex(x => x.StoredFileName).IsUnique();
            e.Property(x => x.UploadedOn).HasColumnType("datetime2");
        });

        mb.Entity<RuleEvaluationResult>(e =>
        {
            e.ToTable("RuleEvaluationResults");
            e.HasKey(x => x.ResultId);
            e.HasOne(x => x.Claim).WithMany(c => c.RuleResults).HasForeignKey(x => x.ClaimId);
            e.Property(x => x.EvaluatedOn).HasColumnType("datetime2");
        });

        mb.Entity<ClaimStatusHistory>(e =>
        {
            e.ToTable("ClaimStatusHistory");
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Claim).WithMany(c => c.StatusHistory).HasForeignKey(x => x.ClaimId);
            e.Property(x => x.ChangedBy).HasMaxLength(450);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ChangedBy);
            e.Property(x => x.ChangedOn).HasColumnType("datetime2");
        });

        mb.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLogs");
            e.HasKey(x => x.LogId);
            e.Property(x => x.UserId).HasMaxLength(450);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).IsRequired(false);
            e.Property(x => x.Timestamp).HasColumnType("datetime2");
            e.HasIndex(x => x.Timestamp);
        });

        // ---------- Delete behaviour ----------
        // Restrict on every reference FK of the domain model; cascade only from a Claim to its child rows.
        var claimChildren = new[] { typeof(ClaimBillItem), typeof(ClaimDocument), typeof(RuleEvaluationResult), typeof(ClaimStatusHistory) };
        foreach (var entity in mb.Model.GetEntityTypes().Where(t => t.ClrType.Namespace == typeof(Claim).Namespace))
        {
            foreach (var fk in entity.GetForeignKeys())
            {
                var isClaimChild = claimChildren.Contains(entity.ClrType) && fk.PrincipalEntityType.ClrType == typeof(Claim);
                fk.DeleteBehavior = isClaimChild ? DeleteBehavior.Cascade : DeleteBehavior.Restrict;
            }
        }
    }
}
