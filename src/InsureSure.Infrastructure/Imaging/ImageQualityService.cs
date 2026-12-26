using System.Globalization;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Core.Rules;
using Microsoft.Extensions.Logging;
using OpenCvSharp;
using SkiaSharp;

namespace InsureSure.Infrastructure.Imaging;

/// <summary>
/// OpenCvSharp checks. PDF pages are rendered with PDFtoImage (PDFium) to an SKBitmap, encoded to PNG in memory and loaded with Cv2.ImDecode.
/// If the native OpenCV / PDFium runtime is missing, the document is left NotChecked instead of failing the request.
/// </summary>
public sealed class ImageQualityService : IImageQualityService
{
    private const int PdfRenderDpi = 150; // A4 at 150 dpi = 1240 × 1754 px
    private readonly ILogger<ImageQualityService> _logger;

    public ImageQualityService(ILogger<ImageQualityService> logger) => _logger = logger;

    public ImageQualityResult Analyze(byte[] content, string contentType, RuleSettingsSnapshot settings)
    {
        if (!settings.ImageChecksEnabled)
            return new ImageQualityResult(QualityStatus.NotChecked, null, null, null, null, "Image checks are switched off (RuleSettings.ImageChecksEnabled).");

        try
        {
            var imageBytes = contentType == "application/pdf" ? RenderFirstPdfPage(content) : content;
            using var gray = Cv2.ImDecode(imageBytes, ImreadModes.Grayscale);
            if (gray.Empty())
                return new ImageQualityResult(QualityStatus.Poor, null, null, null, null, "The file could not be read as an image.");
            return Measure(gray, settings);
        }
        catch (Exception ex) when (ex is DllNotFoundException or TypeInitializationException or BadImageFormatException or EntryPointNotFoundException)
        {
            _logger.LogWarning(ex, "Native image runtime unavailable; document left NotChecked.");
            return new ImageQualityResult(QualityStatus.NotChecked, null, null, null, null, "Image check unavailable on this server (native runtime missing).");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Image check failed.");
            return new ImageQualityResult(QualityStatus.Poor, null, null, null, null, "The document could not be rendered for the quality check.");
        }
    }

    internal static ImageQualityResult Measure(Mat gray, RuleSettingsSnapshot s)
    {
        using var lap = new Mat();
        Cv2.Laplacian(gray, lap, MatType.CV_64F);
        Cv2.MeanStdDev(lap, out _, out var std);
        var blur = std.Val0 * std.Val0;
        var brightness = Cv2.Mean(gray).Val0;
        int width = gray.Width, height = gray.Height;

        var problems = new List<string>();
        if (blur < s.BlurThreshold) problems.Add($"blurry (sharpness {F(blur)} < {F(s.BlurThreshold)})");
        if (brightness < s.MinBrightness) problems.Add($"too dark (brightness {F(brightness)} < {F(s.MinBrightness)})");
        if (brightness > s.MaxBrightness) problems.Add($"too bright (brightness {F(brightness)} > {F(s.MaxBrightness)})");
        if (width < s.MinWidth || height < s.MinHeight) problems.Add($"low resolution ({width}×{height} < {s.MinWidth}×{s.MinHeight})");

        string? remarks = null;
        if (problems.Count > 0)
        {
            var text = string.Join("; ", problems);
            remarks = char.ToUpperInvariant(text[0]) + text[1..] + ".";
        }
        return new ImageQualityResult(problems.Count == 0 ? QualityStatus.Ok : QualityStatus.Poor,
            Math.Round(blur, 2), Math.Round(brightness, 2), width, height, remarks);
    }

    private static byte[] RenderFirstPdfPage(byte[] pdf)
    {
#pragma warning disable CA1416 // PDFtoImage supports Windows, Linux and macOS
        using var bitmap = PDFtoImage.Conversion.ToImage(pdf, page: 0, options: new PDFtoImage.RenderOptions(Dpi: PdfRenderDpi));
#pragma warning restore CA1416
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
}
