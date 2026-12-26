using InsureSure.Core.Enums;
using InsureSure.Core.Rules;

namespace InsureSure.Core.Interfaces;

public sealed record ImageQualityResult(QualityStatus Status, double? BlurScore, double? Brightness, int? Width, int? Height, string? Remarks);

/// <summary>Section 7.3 image quality: variance of the Laplacian (blur), mean grayscale (brightness) and size. PDFs: first page only.</summary>
public interface IImageQualityService
{
    ImageQualityResult Analyze(byte[] content, string contentType, RuleSettingsSnapshot settings);
}

/// <summary>Section 9 – QuestPDF export of the readiness report.</summary>
public interface IReportService
{
    byte[] RenderPdf(Reports.ReadinessReport report);
}
