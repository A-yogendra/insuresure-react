namespace InsureSure.Core.Interfaces;

public record StoredFile(string StoredFileName, string ContentType, long SizeBytes);

public class FileValidationException : Exception
{
    public FileValidationException(string message) : base(message) { }
}

/// <summary>Claim document storage outside wwwroot. Files are renamed to a GUID.</summary>
public interface IFileStorageService
{
    /// <summary>Validates size, extension and magic bytes, then stores the file. Throws <see cref="FileValidationException"/>.</summary>
    Task<StoredFile> SaveAsync(int claimId, Stream content, string originalFileName, long maxBytes, CancellationToken ct = default);

    Stream OpenRead(int claimId, string storedFileName);

    string GetPhysicalPath(int claimId, string storedFileName);

    void Delete(int claimId, string storedFileName);
}
