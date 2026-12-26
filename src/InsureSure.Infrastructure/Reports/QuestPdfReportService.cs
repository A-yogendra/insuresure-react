using System.Globalization;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Core.Reports;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace InsureSure.Infrastructure.Reports;

/// <summary>Section 9 – Claim Readiness Report as PDF (QuestPDF Community licence, set in Program.cs).</summary>
public sealed class QuestPdfReportService : IReportService
{
    private static readonly CultureInfo India = CultureInfo.GetCultureInfo("en-IN");
    private const string Primary = "#0B5ED7";
    private const string Muted = "#6C757D";

    public byte[] RenderPdf(ReadinessReport r) => Document.Create(doc =>
    {
        doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(32);
            page.DefaultTextStyle(t => t.FontSize(9).FontColor("#212529"));

            page.Header().Column(col =>
            {
                col.Item().Row(row =>
                {
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text("InsureSure").FontSize(18).Bold().FontColor(Primary);
                        c.Item().Text("Claim Readiness Report").FontSize(12).SemiBold();
                    });
                    row.ConstantItem(170).AlignRight().Column(c =>
                    {
                        c.Item().AlignRight().Text($"Claim {r.ClaimNumber}").SemiBold();
                        c.Item().AlignRight().Text(r.AssessedOn.HasValue ? $"Checked {r.AssessedOn:dd MMM yyyy, HH:mm}" : "Not yet checked").FontColor(Muted);
                        c.Item().AlignRight().Text($"Status: {Spaced(r.Status.ToString())}").FontColor(Muted);
                    });
                });
                col.Item().PaddingTop(6).LineHorizontal(1).LineColor(Primary);
            });

            page.Content().PaddingTop(10).Column(col =>
            {
                col.Spacing(12);

                // ---- Claim header ----
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(c => { c.ConstantColumn(90); c.RelativeColumn(); c.ConstantColumn(90); c.RelativeColumn(); });
                    void Cell(string label, string value)
                    {
                        t.Cell().PaddingVertical(2).Text(label).FontColor(Muted);
                        t.Cell().PaddingVertical(2).Text(value).SemiBold();
                    }
                    Cell("Policy", $"{r.PolicyNumber} ({r.PlanName})");
                    Cell("Member", $"{r.MemberName} ({r.Relationship})");
                    Cell("Hospital", r.Hospital);
                    Cell("Diagnosis", r.Diagnosis);
                    Cell("Admission", r.AdmissionDate.ToString("dd MMM yyyy, HH:mm", India));
                    Cell("Discharge", r.DischargeDate.ToString("dd MMM yyyy, HH:mm", India));
                    Cell("Claim type", Spaced(r.ClaimType.ToString()));
                    Cell("Bill total", Money(r.BillTotal));
                });

                // ---- Score summary ----
                col.Item().Background("#F1F5FB").Padding(10).Row(row =>
                {
                    row.ConstantItem(90).Column(c =>
                    {
                        c.Item().Text(r.Score?.ToString() ?? "—").FontSize(28).Bold().FontColor(BandColour(r.Band));
                        c.Item().Text("Likelihood score (max 95)").FontSize(7).FontColor(Muted);
                    });
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text(t => { t.Span("Band: ").FontColor(Muted); t.Span(r.Band.HasValue ? Spaced(r.Band.ToString()!) : "—").SemiBold(); });
                        c.Item().Text(t => { t.Span("Eligibility: ").FontColor(Muted); t.Span(r.Eligibility.HasValue ? Spaced(r.Eligibility.ToString()!) : "—").SemiBold(); });
                        c.Item().Text(t => { t.Span("Status: ").FontColor(Muted); t.Span(Spaced(r.Status.ToString())).SemiBold(); });
                    });
                    row.ConstantItem(170).AlignRight().Column(c =>
                    {
                        c.Item().AlignRight().Text(t => { t.Span("Insurer pays (estimate)  ").FontColor(Muted); t.Span(Money(r.InsurerPays)).Bold().FontSize(11); });
                        c.Item().AlignRight().Text(t => { t.Span("Customer pays  ").FontColor(Muted); t.Span(Money(r.CustomerPays)).Bold().FontSize(11); });
                        if (r.ApprovedAmount.HasValue)
                            c.Item().AlignRight().Text(t => { t.Span("Approved  ").FontColor(Muted); t.Span(Money(r.ApprovedAmount)).Bold(); });
                    });
                });

                // ---- Action items ----
                if (r.ActionItems.Count > 0)
                {
                    col.Item().Element(Section("Action items"));
                    col.Item().Column(c =>
                    {
                        foreach (var a in r.ActionItems) c.Item().PaddingBottom(2).Text($"•  {a}");
                    });
                }

                // ---- Room tip ----
                if (r.RoomTip != null)
                {
                    col.Item().Background("#FFF8E1").Border(0.5f).BorderColor("#FFC107").Padding(8).Text(t =>
                    {
                        t.Span("Room-choice tip: ").Bold();
                        t.Span(r.RoomTip);
                    });
                }

                // ---- Rule checks ----
                col.Item().Element(Section("Eligibility and rule checks"));
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(c => { c.ConstantColumn(22); c.RelativeColumn(); c.ConstantColumn(40); });
                    foreach (var rule in r.Rules)
                    {
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(3).Width(11).Height(11).Svg(Icon(rule.Mark));
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(3).Text(rule.Message);
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(3).AlignRight()
                            .Text(rule.ScoreImpact == 0 ? "" : rule.ScoreImpact.ToString(CultureInfo.InvariantCulture)).FontColor(Colors.Red.Darken2);
                    }
                });

                // ---- Documents ----
                col.Item().Element(Section("Documents"));
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(c => { c.RelativeColumn(3); c.RelativeColumn(1.4f); c.RelativeColumn(3); c.RelativeColumn(1.2f); });
                    t.Header(h =>
                    {
                        foreach (var head in new[] { "Document type", "Required", "Status", "Quality" })
                            h.Cell().Background("#E9ECEF").Padding(3).Text(head).SemiBold();
                    });
                    foreach (var d in r.Documents)
                    {
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3).Text(d.DocumentType);
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3).Text(d.Requirement);
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3)
                            .Text(d.Uploaded ? $"Uploaded – {d.FileName}" : "Missing").FontColor(d.Uploaded ? "#212529" : Colors.Red.Darken2);
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3)
                            .Text(d.Quality.HasValue ? Spaced(d.Quality.ToString()!) : "—")
                            .FontColor(d.Quality == QualityStatus.Poor ? Colors.Red.Darken2 : "#212529");
                    }
                });

                // ---- Payout ----
                col.Item().Element(Section("Payout estimate"));
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(c => { c.RelativeColumn(2); c.RelativeColumn(1.3f); c.RelativeColumn(1.3f); c.RelativeColumn(1.3f); c.RelativeColumn(3); });
                    t.Header(h =>
                    {
                        h.Cell().Background("#E9ECEF").Padding(3).Text("Category").SemiBold();
                        foreach (var head in new[] { "Billed", "Payable", "Deducted" }) h.Cell().Background("#E9ECEF").Padding(3).AlignRight().Text(head).SemiBold();
                        h.Cell().Background("#E9ECEF").Padding(3).Text("Reason").SemiBold();
                    });
                    foreach (var l in r.Lines)
                    {
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3).Text(l.Category);
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3).AlignRight().Text(Money(l.Billed));
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3).AlignRight().Text(Money(l.Payable));
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3).AlignRight().Text(Money(l.Deducted));
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3).Text(l.Reason ?? "").FontSize(8);
                    }
                    t.Cell().Padding(3).Text("Line totals").SemiBold();
                    t.Cell().Padding(3).AlignRight().Text(Money(r.LinesBilled)).SemiBold();
                    t.Cell().Padding(3).AlignRight().Text(Money(r.LinesPayable)).SemiBold();
                    t.Cell().Padding(3).AlignRight().Text(Money(r.LinesDeducted)).SemiBold();
                    t.Cell().Padding(3).Text("Subtotal before sub-limit, deductible and co-pay").FontSize(8).FontColor(Muted);
                });
                if (r.ClaimLevelSteps.Count > 0)
                {
                    col.Item().Column(c =>
                    {
                        c.Item().Text("Claim-level steps").SemiBold();
                        foreach (var s in r.ClaimLevelSteps) c.Item().Text($"•  {s}");
                    });
                }
                col.Item().AlignRight().Width(260).Table(t =>
                {
                    t.ColumnsDefinition(c => { c.RelativeColumn(); c.ConstantColumn(100); });
                    t.Cell().Padding(3).Text("Insurer pays (estimate)").Bold();
                    t.Cell().Padding(3).AlignRight().Text(Money(r.InsurerPays)).Bold().FontColor(Colors.Green.Darken3);
                    t.Cell().Padding(3).Text("Customer pays").Bold();
                    t.Cell().Padding(3).AlignRight().Text(Money(r.CustomerPays)).Bold().FontColor(Colors.Red.Darken2);
                });
            });

            page.Footer().Column(col =>
            {
                col.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);
                col.Item().PaddingTop(4).Row(row =>
                {
                    row.RelativeItem().Text(ReadinessReport.Disclaimer).Italic().FontColor(Muted);
                    row.ConstantItem(60).AlignRight().Text(t => { t.CurrentPageNumber(); t.Span(" / "); t.TotalPages(); });
                });
            });
        });
    }).GeneratePdf();

    private static Action<IContainer> Section(string title) =>
        c => c.BorderBottom(1).BorderColor(Colors.Grey.Lighten1).PaddingBottom(2).Text(title).FontSize(11).SemiBold().FontColor(Primary);

    /// <summary>✔ / ✖ / ! / ℹ drawn as SVG so the PDF needs no symbol font (works the same on Windows, Linux and macOS).</summary>
    private static string Icon(ReportMark m)
    {
        var (colour, glyph) = m switch
        {
            ReportMark.Passed => ("#198754", "<path d=\"M6 12.5l4 4 8-9\" stroke=\"white\" stroke-width=\"2.6\" fill=\"none\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>"),
            ReportMark.Failed => ("#DC3545", "<path d=\"M7.5 7.5l9 9M16.5 7.5l-9 9\" stroke=\"white\" stroke-width=\"2.6\" stroke-linecap=\"round\"/>"),
            ReportMark.Warning => ("#FD7E14", "<path d=\"M12 6v7.5\" stroke=\"white\" stroke-width=\"2.8\" stroke-linecap=\"round\"/><circle cx=\"12\" cy=\"17.5\" r=\"1.6\" fill=\"white\"/>"),
            _ => ("#0D6EFD", "<circle cx=\"12\" cy=\"7\" r=\"1.6\" fill=\"white\"/><path d=\"M12 11v7\" stroke=\"white\" stroke-width=\"2.8\" stroke-linecap=\"round\"/>")
        };
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><circle cx=\"12\" cy=\"12\" r=\"12\" fill=\"{colour}\"/>{glyph}</svg>";
    }

    private static string BandColour(ScoreBand? b) => b switch
    {
        ScoreBand.High => Colors.Green.Darken2,
        ScoreBand.Medium => Colors.Orange.Darken2,
        ScoreBand.Low => Colors.Red.Darken2,
        _ => Colors.Grey.Darken2
    };

    private static string Money(decimal? v) => v.HasValue ? "₹" + v.Value.ToString(v.Value == decimal.Truncate(v.Value) ? "#,##,##0" : "#,##,##0.00", India) : "—";

    private static string Spaced(string s) => System.Text.RegularExpressions.Regex.Replace(s, "(?<=[a-z])(?=[A-Z])", " ");
}
