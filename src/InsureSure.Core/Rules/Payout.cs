using System.Globalization;
using InsureSure.Core.Entities;

namespace InsureSure.Core.Rules;

public sealed record PayoutLine(
    int Key,
    string CategoryName,
    bool IsRoomRent,
    bool IsIcu,
    bool IsProportionateApplicable,
    bool IsNonPayableCategory,
    bool HasNonPayableItem,
    int? Days,
    decimal? RatePerDay,
    decimal BilledAmount)
{
    public static PayoutLine From(ClaimBillItem item) => new(
        item.BillItemId, item.Category!.Name, item.Category.IsRoomRent, item.Category.IsIcu, item.Category.IsProportionateApplicable,
        item.Category.IsNonPayable, item.NonPayableItemId.HasValue, item.Days, item.RatePerDay, item.BilledAmount);
}

public sealed record PayoutInput(
    decimal SumInsured,
    decimal RoomRentPercent,
    decimal IcuRentPercent,
    decimal CoPayPercent,
    decimal Deductible,
    decimal? SubLimit,
    decimal? RemainingSumInsured,
    decimal EnteredBillTotal,
    IReadOnlyList<PayoutLine> Lines,
    int ExceedsSiPenalty);

public sealed record PayoutLineResult(int Key, decimal Billed, decimal Payable, decimal Deducted, string? Reason);

public sealed record RoomTip(decimal WardCap, decimal AvoidedDeductions, decimal OutOfPocketSaving, decimal HypotheticalBillTotal, decimal HypotheticalCustomerPays)
{
    public string Message =>
        $"A ₹{Money(WardCap)}/day room would have avoided ₹{Money(AvoidedDeductions)} in room-rent and proportionate deductions, " +
        $"saving you ₹{Money(OutOfPocketSaving)} after co-pay.";

    public static string Money(decimal v) =>
        v.ToString(v == decimal.Truncate(v) ? "#,##,##0" : "#,##,##0.00", CultureInfo.GetCultureInfo("en-IN"));
}

public sealed record PayoutResult(
    IReadOnlyList<PayoutLineResult> Lines,
    decimal WardCap,
    decimal IcuCap,
    decimal ProportionateRatio,
    decimal LineSubtotal,
    decimal SubLimitDeduction,
    decimal DeductibleApplied,
    decimal CoPayAmount,
    decimal SiCapDeduction,
    decimal EstimatedPayable,
    decimal CustomerPays,
    IReadOnlyList<RuleResult> Results,
    RoomTip? RoomTip)
{
    public decimal LineDeductedTotal => Lines.Sum(l => l.Deducted);
}
