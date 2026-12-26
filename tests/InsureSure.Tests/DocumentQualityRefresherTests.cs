using InsureSure.Core.Entities;
using InsureSure.Core.Enums;
using InsureSure.Core.Interfaces;
using InsureSure.Core.Rules;
using InsureSure.Infrastructure.Imaging;
using InsureSure.Infrastructure.Seed;

namespace InsureSure.Tests;

/// <summary>A document row whose stored file is missing must not break the readiness check.</summary>
public class DocumentQualityRefresherTests
{
    private sealed class MissingFileStorage(Exception error) : IFileStorageService
    {
        public Task<StoredFile> SaveAsync(int claimId, Stream content, string originalFileName, long maxBytes, CancellationToken ct = default) => throw new NotSupportedException();
        public Stream OpenRead(int claimId, string storedFileName) => throw error;
        public string GetPhysicalPath(int claimId, string storedFileName) => throw new NotSupportedException();
        public void Delete(int claimId, string storedFileName) { }
    }

    private sealed class Settings : IRuleSettingsProvider
    {
        public Task<RuleSettingsSnapshot> GetAsync() =>
            Task.FromResult(new RuleSettingsSnapshot(ReferenceData.RuleSettings().ToDictionary(s => s.SettingKey, s => s.SettingValue)));
    }

    private sealed class NeverCalledImages : IImageQualityService
    {
        public ImageQualityResult Analyze(byte[] content, string contentType, RuleSettingsSnapshot settings) =>
            throw new InvalidOperationException("Analyze must not run for a missing file.");
    }

    public static TheoryData<Exception> MissingFileErrors => new()
    {
        new FileNotFoundException(),
        new DirectoryNotFoundException(),
    };

    [Theory]
    [MemberData(nameof(MissingFileErrors))]
    public async Task Missing_stored_file_leaves_document_not_checked(Exception error)
    {
        var doc = new ClaimDocument { ClaimId = 1, StoredFileName = "gone.png", ContentType = "image/png", QualityStatus = QualityStatus.NotChecked };
        var refresher = new DocumentQualityRefresher(new NeverCalledImages(), new MissingFileStorage(error), new Settings());

        await refresher.RefreshAsync([doc]);

        Assert.Equal(QualityStatus.NotChecked, doc.QualityStatus);
        Assert.Equal("Stored file not found.", doc.Remarks);
    }
}
