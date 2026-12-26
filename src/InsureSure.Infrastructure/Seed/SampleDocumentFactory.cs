using QuestPDF.Fluent;
using QuestPDF.Helpers;
using SkiaSharp;

namespace InsureSure.Infrastructure.Seed;

/// <summary>
/// Generates synthetic claim documents for the demo personas. Pages use an off-white "scanned paper"
/// background so their mean brightness sits inside the default 50–220 window.
/// </summary>
public static class SampleDocumentFactory
{
    private const int Width = 1240;   // A4 at 150 DPI
    private const int Height = 1754;
    private static readonly SKColor Paper = new(206, 203, 194);
    private static readonly SKColor Ink = new(30, 30, 40);
    private static readonly SKColor Header = new(32, 74, 135);

    /// <summary>A clear, readable PNG page.</summary>
    public static byte[] ClearPng(string title, IEnumerable<string> lines) => Encode(Render(title, lines));

    /// <summary>The same page, heavily blurred (fails the variance-of-Laplacian check).</summary>
    public static byte[] BlurryPng(string title, IEnumerable<string> lines)
    {
        using var sharp = Render(title, lines);
        using var blurred = new SKBitmap(Width, Height);
        using (var canvas = new SKCanvas(blurred))
        using (var paint = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(9f, 9f) })
        using (var image = SKImage.FromBitmap(sharp))
        {
            canvas.Clear(Paper);
            canvas.DrawImage(image, 0, 0, SKSamplingOptions.Default, paint);
        }
        return Encode(blurred);
    }

    private static SKBitmap Render(string title, IEnumerable<string> lines)
    {
        var bmp = new SKBitmap(Width, Height);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(Paper);

        using var headerPaint = new SKPaint { Color = Header, IsAntialias = true };
        canvas.DrawRect(new SKRect(0, 0, Width, 170), headerPaint);

        using var white = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var ink = new SKPaint { Color = Ink, IsAntialias = true };
        using var rule = new SKPaint { Color = new SKColor(90, 90, 100), StrokeWidth = 3, IsAntialias = true };
        using var titleFont = new SKFont(SKTypeface.Default, 54) { Embolden = true };
        using var subFont = new SKFont(SKTypeface.Default, 30);
        using var bodyFont = new SKFont(SKTypeface.Default, 34);

        canvas.DrawText(title, 70, 95, SKTextAlign.Left, titleFont, white);
        canvas.DrawText("SYNTHETIC DEMO DOCUMENT – NOT A REAL RECORD", 70, 145, SKTextAlign.Left, subFont, white);

        var y = 280f;
        foreach (var line in lines)
        {
            canvas.DrawText(line, 80, y, SKTextAlign.Left, bodyFont, ink);
            y += 62;
            if (y > Height - 200) break;
        }

        canvas.DrawLine(80, Height - 260, Width - 80, Height - 260, rule);
        canvas.DrawText("Signature / Seal: ______________________", 80, Height - 190, SKTextAlign.Left, bodyFont, ink);
        canvas.DrawText("InsureSure sample generator", 80, Height - 120, SKTextAlign.Left, subFont, ink);
        return bmp;
    }

    private static byte[] Encode(SKBitmap bmp)
    {
        using var image = SKImage.FromBitmap(bmp);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>An itemised final bill as a PDF (exercises the PDF → image path of the quality check).</summary>
    public static byte[] FinalBillPdf(string hospital, string patient, string billNo, DateOnly billDate,
        IEnumerable<(string Item, decimal Amount)> items)
    {
        var rows = items.ToList();
        var total = rows.Sum(r => r.Amount);
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.PageColor("#CECBC2");
                page.DefaultTextStyle(t => t.FontSize(12).FontColor("#1E1E28"));

                page.Header().Background("#204A87").Padding(16).Column(col =>
                {
                    col.Item().Text("FINAL BILL WITH BREAKUP").FontSize(22).Bold().FontColor(Colors.White);
                    col.Item().Text("SYNTHETIC DEMO DOCUMENT – NOT A REAL RECORD").FontSize(10).FontColor(Colors.White);
                });

                page.Content().PaddingVertical(20).Column(col =>
                {
                    col.Spacing(6);
                    col.Item().Text($"Hospital: {hospital}");
                    col.Item().Text($"Patient: {patient}");
                    col.Item().Text($"Bill no.: {billNo}    Date: {billDate:dd MMM yyyy}");
                    col.Item().PaddingTop(10).Table(table =>
                    {
                        table.ColumnsDefinition(c => { c.RelativeColumn(3); c.RelativeColumn(1); });
                        table.Header(h =>
                        {
                            h.Cell().BorderBottom(1).Padding(4).Text("Particulars").Bold();
                            h.Cell().BorderBottom(1).Padding(4).AlignRight().Text("Amount (Rs.)").Bold();
                        });
                        foreach (var (item, amount) in rows)
                        {
                            table.Cell().BorderBottom(0.5f).Padding(4).Text(item);
                            table.Cell().BorderBottom(0.5f).Padding(4).AlignRight().Text(amount.ToString("N2"));
                        }
                        table.Cell().Padding(4).Text("TOTAL").Bold();
                        table.Cell().Padding(4).AlignRight().Text(total.ToString("N2")).Bold();
                    });
                });

                page.Footer().Text("Authorised signatory: ____________________").FontSize(11);
            });
        }).GeneratePdf();
    }
}
