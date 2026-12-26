using InsureSure.Core.Entities;
using InsureSure.Core.Interfaces;
using InsureSure.Infrastructure.Services;

namespace InsureSure.Infrastructure.Imaging;

/// <summary>Runs the image check on stored documents and writes BlurScore, Brightness, Width, Height, QualityStatus and Remarks (caller saves).</summary>
public sealed class DocumentQualityRefresher : IDocumentQualityRefresher
{
    private readonly IImageQualityService _images;
    private readonly IFileStorageService _files;
    private readonly IRuleSettingsProvider _settings;

    public DocumentQualityRefresher(IImageQualityService images, IFileStorageService files, IRuleSettingsProvider settings)
    {
        _images = images;
        _files = files;
        _settings = settings;
    }

    public async Task RefreshAsync(IEnumerable<ClaimDocument> documents)
    {
        var settings = await _settings.GetAsync();
        foreach (var doc in documents.ToList())
        {
            byte[] bytes;
            try
            {
                await using var stream = _files.OpenRead(doc.ClaimId, doc.StoredFileName);
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms);
                bytes = ms.ToArray();
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                // The database row exists but the file is gone (e.g. App_Data was cleared or the
                // database was seeded from another checkout). Leave the document NotChecked so the
                // readiness check still runs instead of failing the whole request.
                doc.Remarks = "Stored file not found.";
                continue;
            }

            var r = _images.Analyze(bytes, doc.ContentType, settings);
            doc.QualityStatus = r.Status;
            doc.BlurScore = r.BlurScore;
            doc.Brightness = r.Brightness;
            doc.Width = r.Width;
            doc.Height = r.Height;
            doc.Remarks = r.Remarks;
        }
    }
}
