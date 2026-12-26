using System.ComponentModel.DataAnnotations;
using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Infrastructure.Seed;

namespace InsureSure.Tests;

/// <summary>Milestone 9 – the validation the admin CRUD relies on (Section 8).</summary>
public class AdminValidationTests
{
    private static List<ValidationResult> Validate(object o)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(o, new ValidationContext(o), results, validateAllProperties: true);
        return results;
    }

    private static InsurancePlan ValidPlan() => ReferenceData.Plans().First();

    [Fact]
    public void Seeded_plans_are_valid() => Assert.All(ReferenceData.Plans(), p => Assert.Empty(Validate(p)));

    [Theory]
    [InlineData(nameof(InsurancePlan.RoomRentPercent), 101)]
    [InlineData(nameof(InsurancePlan.CoPayPercent), -1)]
    [InlineData(nameof(InsurancePlan.FloaterChildLoadPercent), 150)]
    public void Percentages_must_be_between_0_and_100(string property, int value)
    {
        var plan = ValidPlan();
        typeof(InsurancePlan).GetProperty(property)!.SetValue(plan, (decimal)value);
        Assert.Contains(Validate(plan), r => r.MemberNames.Contains(property));
    }

    [Theory]
    [InlineData(nameof(InsurancePlan.PedWaitingMonths), 37)]
    [InlineData(nameof(InsurancePlan.DefaultSpecificWaitingMonths), -1)]
    public void Waiting_months_must_be_between_0_and_36(string property, int value)
    {
        var plan = ValidPlan();
        typeof(InsurancePlan).GetProperty(property)!.SetValue(plan, value);
        Assert.Contains(Validate(plan), r => r.MemberNames.Contains(property));
        Assert.NotEmpty(Validate(new PlanDiseaseRule { PlanId = 1, DiseaseId = 1, WaitingMonths = 40 }));
    }

    [Fact]
    public void Entry_ages_are_0_to_100_and_min_not_above_max()
    {
        var plan = ValidPlan();
        plan.MinEntryAge = 70;
        plan.MaxEntryAge = 60;
        Assert.Contains(Validate(plan), r => r.ErrorMessage!.Contains("less than or equal"));
        plan.MinEntryAge = 0;
        plan.MaxEntryAge = 101;
        Assert.Contains(Validate(plan), r => r.MemberNames.Contains(nameof(InsurancePlan.MaxEntryAge)));
    }

    [Fact]
    public void Rule_setting_value_must_match_its_data_type()
    {
        Assert.NotEmpty(Validate(new RuleSetting { SettingKey = "MaxScore", SettingValue = "ninety", DataType = SettingDataType.Int }));
        Assert.Empty(Validate(new RuleSetting { SettingKey = "MaxScore", SettingValue = "95", DataType = SettingDataType.Int }));
        Assert.All(ReferenceData.RuleSettings(), s => Assert.Empty(Validate(s)));
    }

    [Fact]
    public void Bill_category_cannot_be_room_and_icu() =>
        Assert.NotEmpty(Validate(new BillCategory { Name = "Both", IsRoomRent = true, IsIcu = true }));
}
