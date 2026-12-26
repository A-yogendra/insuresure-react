using InsureSure.Core.Enums;
using InsureSure.Core.Rules;
using InsureSure.Infrastructure.Imaging;
using InsureSure.Infrastructure.Seed;
using Microsoft.Extensions.Logging.Abstractions;
using OpenCvSharp;

namespace InsureSure.Tests;

/// <summary>Milestone 6 – OpenCvSharp checks on generated images and on the seeded sample documents.</summary>
public class ImageQualityTests
{
    static ImageQualityTests() => QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

    private static readonly ImageQualityService Service = new(NullLogger<ImageQualityService>.Instance);
    private static readonly string[] Lines = Enumerable.Range(1, 30).Select(i => $"Line {i}: Consultation and investigation charges ₹{i * 1250:N0}").ToArray();

    private static RuleSettingsSnapshot Settings(bool enabled = true)
    {
        var values = ReferenceData.RuleSettings().ToDictionary(s => s.SettingKey, s => s.SettingValue);
        values[RuleSettingKeys.ImageChecksEnabled] = enabled ? "true" : "false";
        return new RuleSettingsSnapshot(values);
    }

    private static byte[] Png(Mat m)
    {
        Cv2.ImEncode(".png", m, out var bytes);
        return bytes;
    }

    private static Mat TextPage(int width = 1240, int height = 1754, int background = 205)
    {
        var m = new Mat(height, width, MatType.CV_8UC1, new Scalar(background));
        for (var y = 80; y < height - 40; y += 40)
            Cv2.PutText(m, "INVOICE ITEM  12  ROOM  8000  DOCTOR  40000", new Point(40, y), HersheyFonts.HersheySimplex, 1.0, new Scalar(20), 2);
        return m;
    }

    [Fact]
    public void Sharp_well_lit_page_is_ok()
    {
        using var page = TextPage();
        var r = Service.Analyze(Png(page), "image/png", Settings());
        Assert.Equal(QualityStatus.Ok, r.Status);
        Assert.True(r.BlurScore >= 100);
        Assert.Equal(1240, r.Width);
    }

    [Fact]
    public void Blurred_page_is_poor()
    {
        using var page = TextPage();
        using var blurred = new Mat();
        Cv2.GaussianBlur(page, blurred, new Size(0, 0), 9);
        var r = Service.Analyze(Png(blurred), "image/png", Settings());
        Assert.Equal(QualityStatus.Poor, r.Status);
        Assert.Contains("blurry", r.Remarks, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Dark_page_is_poor()
    {
        using var page = TextPage(background: 25);
        var r = Service.Analyze(Png(page), "image/png", Settings());
        Assert.Equal(QualityStatus.Poor, r.Status);
        Assert.Contains("dark", r.Remarks, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Low_resolution_page_is_poor()
    {
        using var page = TextPage(640, 480);
        var r = Service.Analyze(Png(page), "image/png", Settings());
        Assert.Equal(QualityStatus.Poor, r.Status);
        Assert.Contains("low resolution", r.Remarks, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Switch_off_leaves_documents_not_checked()
    {
        using var page = TextPage();
        Assert.Equal(QualityStatus.NotChecked, Service.Analyze(Png(page), "image/png", Settings(enabled: false)).Status);
    }

    [Fact]
    public void Seeded_clear_and_blurry_scans_are_classified_correctly()
    {
        Assert.Equal(QualityStatus.Ok, Service.Analyze(SampleDocumentFactory.ClearPng("Discharge summary", Lines), "image/png", Settings()).Status);
        Assert.Equal(QualityStatus.Poor, Service.Analyze(SampleDocumentFactory.BlurryPng("Discharge summary", Lines), "image/png", Settings()).Status);
    }

    [Fact]
    public void Pdf_first_page_is_rendered_and_checked()
    {
        var pdf = SampleDocumentFactory.FinalBillPdf("Charminar Multispeciality Hospital", "Ravi Kumar", "B-1001", new DateOnly(2026, 12, 22),
            new[] { ("Room Rent", 24000m), ("Doctor", 40000m), ("OT", 30000m) });
        var r = Service.Analyze(pdf, "application/pdf", Settings());
        Assert.Equal(QualityStatus.Ok, r.Status);
        Assert.InRange(r.Width!.Value, 1230, 1250); // A4 at 150 dpi (PDFium rounds the page size)
    }
}
