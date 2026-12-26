using InsureSure.Core.Interfaces;

namespace InsureSure.Core.Rules;

/// <summary>
/// Section 7.4 payout engine (InsureSure's documented order):
/// line level – 1 non-payable, 2 room/ICU cap, 3 proportionate deduction;
/// claim level – 4 sub-limit, 5 deductible, 6 co-pay, 7 remaining-SI cap.
/// </summary>
public sealed class PayoutService : IPayoutService
{
    public PayoutResult Calculate(ClaimAssessmentContext ctx, PolicyVerification verification)
    {
        var policy = verification.CoveringPolicy ?? ctx.ClaimPolicy;
        var remainingSumInsured = verification.RemainingSumInsured;
        var input = new PayoutInput(
            policy.SumInsured, ctx.Plan.RoomRentPercent, ctx.Plan.IcuRentPercent, ctx.Plan.CoPayPercent, ctx.Plan.Deductible,
            ctx.PlanDiseaseRule?.SubLimitAmount, remainingSumInsured, ctx.Claim.EnteredBillTotal,
            ctx.Claim.BillItems.Select(PayoutLine.From).ToList(), ctx.Settings.ExceedsSiPenalty);
        return Calculate(input);
    }

    public PayoutResult Calculate(PayoutInput input)
    {
        var core = Compute(input);
        var tip = ComputeRoomTip(input, core);
        if (tip == null) return core;

        var results = core.Results.ToList();
        results.Add(RuleResult.Info(RuleNames.RoomTip, tip.Message));
        return core with { RoomTip = tip, Results = results };
    }

    private static PayoutResult Compute(PayoutInput input)
    {
        var results = new List<RuleResult>();
        var wardCap = Round(input.SumInsured * input.RoomRentPercent / 100m);
        var icuCap = Round(input.SumInsured * input.IcuRentPercent / 100m);

        // Phase 1 assumption: at most one ward (non-ICU) room row. No ward row or a non-positive rate → ratio 1.
        var ward = input.Lines.FirstOrDefault(l => l.IsRoomRent && !l.IsIcu);
        var ratio = ward?.RatePerDay is > 0m ? Math.Min(1m, wardCap / ward.RatePerDay.Value) : 1m;

        var lines = new List<PayoutLineResult>();
        foreach (var line in input.Lines)
        {
            decimal payable;
            string? reason = null;

            if (line.IsNonPayableCategory || line.HasNonPayableItem)
            {
                payable = 0m;
                reason = "Non-payable item";
            }
            else if ((line.IsRoomRent || line.IsIcu) && line.Days is > 0 && line.RatePerDay is > 0m)
            {
                var cap = line.IsIcu ? icuCap : wardCap;
                payable = line.Days.Value * Math.Min(line.RatePerDay.Value, cap);
                if (line.RatePerDay.Value > cap)
                    reason = $"{(line.IsIcu ? "ICU charges" : "Room rent")} capped at ₹{RoomTip.Money(cap)}/day";
                // A room line whose billed amount differs from Days × Rate never pays more than was billed.
                payable = Math.Min(payable, line.BilledAmount);
            }
            else if (line.IsProportionateApplicable && ratio < 1m)
            {
                payable = Round(line.BilledAmount * ratio);
                reason = $"Proportionate deduction ({RoomTip.Money(Math.Round((1m - ratio) * 100m, 2))}%)";
            }
            else
            {
                payable = line.BilledAmount;
            }

            payable = Round(payable);
            lines.Add(new PayoutLineResult(line.Key, line.BilledAmount, payable, line.BilledAmount - payable, reason));
        }

        // ---- claim level (never spread back to lines) ----
        var subtotal = lines.Sum(l => l.Payable);
        results.Add(RuleResult.Info(RuleNames.PayoutSubtotal,
            $"Payable after line-level deductions: ₹{RoomTip.Money(subtotal)} of ₹{RoomTip.Money(lines.Sum(l => l.Billed))} billed."));

        var amount = subtotal;
        var subLimitDeduction = 0m;
        if (input.SubLimit.HasValue && amount > input.SubLimit.Value)
        {
            subLimitDeduction = amount - input.SubLimit.Value;
            amount = input.SubLimit.Value;
            results.Add(RuleResult.Info(RuleNames.PayoutSubLimit,
                $"Disease sub-limit of ₹{RoomTip.Money(input.SubLimit.Value)} applied (−₹{RoomTip.Money(subLimitDeduction)})."));
        }

        var deductible = Math.Min(amount, Math.Max(0m, input.Deductible));
        if (deductible > 0)
        {
            amount -= deductible;
            results.Add(RuleResult.Info(RuleNames.PayoutDeductible, $"Deductible of ₹{RoomTip.Money(deductible)} applied."));
        }

        var coPay = Round(amount * input.CoPayPercent / 100m);
        if (coPay > 0)
        {
            amount -= coPay;
            results.Add(RuleResult.Info(RuleNames.PayoutCoPay,
                $"Co-pay of {RoomTip.Money(input.CoPayPercent)}% applied (−₹{RoomTip.Money(coPay)})."));
        }

        var siCap = 0m;
        if (input.RemainingSumInsured.HasValue && amount > input.RemainingSumInsured.Value)
        {
            siCap = amount - input.RemainingSumInsured.Value;
            amount = input.RemainingSumInsured.Value;
            results.Add(RuleResult.Warn(RuleNames.PayoutSiCap, input.ExceedsSiPenalty,
                $"Payout capped at the remaining sum insured of ₹{RoomTip.Money(input.RemainingSumInsured.Value)} (−₹{RoomTip.Money(siCap)})."));
        }

        var estimated = Round(amount);
        var customerPays = Math.Max(0m, input.EnteredBillTotal - estimated);
        results.Add(RuleResult.Info(RuleNames.PayoutEstimate,
            $"Estimated insurer payout ₹{RoomTip.Money(estimated)}; you pay ₹{RoomTip.Money(customerPays)}."));

        return new PayoutResult(lines, wardCap, icuCap, ratio, subtotal, subLimitDeduction, deductible, coPay, siCap, estimated, customerPays, results, null);
    }

    /// <summary>
    /// Hypothetical copy of the claim (never saved) with the ward room at the cap: rate = cap, billed = days × cap,
    /// bill total reduced by the same difference; steps 1–7 run again.
    /// </summary>
    private static RoomTip? ComputeRoomTip(PayoutInput input, PayoutResult actual)
    {
        var ward = input.Lines.FirstOrDefault(l => l.IsRoomRent && !l.IsIcu);
        if (ward is not { Days: > 0, RatePerDay: > 0m } || ward.IsNonPayableCategory || ward.HasNonPayableItem) return null;
        if (ward.RatePerDay.Value <= actual.WardCap) return null;

        var cappedBilled = ward.Days.Value * actual.WardCap;
        var hypotheticalLines = input.Lines.Select(l => ReferenceEquals(l, ward)
            ? l with { RatePerDay = actual.WardCap, BilledAmount = cappedBilled }
            : l).ToList();
        var hypotheticalTotal = input.EnteredBillTotal - (ward.BilledAmount - cappedBilled);
        var hypothetical = Compute(input with { Lines = hypotheticalLines, EnteredBillTotal = hypotheticalTotal });

        var avoided = actual.LineDeductedTotal - hypothetical.LineDeductedTotal;
        var saving = actual.CustomerPays - hypothetical.CustomerPays;
        return new RoomTip(actual.WardCap, avoided, saving, hypotheticalTotal, hypothetical.CustomerPays);
    }

    private static decimal Round(decimal v) => decimal.Round(v, 2, MidpointRounding.AwayFromZero);
}
