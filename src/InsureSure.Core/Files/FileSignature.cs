namespace InsureSure.Core.Files;

public record DetectedFileType(string Extension, string ContentType);

/// <summary>Validates uploads by magic bytes as well as extension. Pure C#.</summary>
public static class FileSignature
{
    private static readonly byte[] Pdf = { 0x25, 0x50, 0x44, 0x46 };          // %PDF
    private static readonly byte[] Jpg = { 0xFF, 0xD8, 0xFF };
    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47 };

    public static readonly IReadOnlyDictionary<string, string> AllowedExtensions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png"
    };

    public const int HeaderLength = 8;

    public static DetectedFileType? Detect(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(Pdf)) return new DetectedFileType(".pdf", "application/pdf");
        if (header.StartsWith(Jpg)) return new DetectedFileType(".jpg", "image/jpeg");
        if (header.StartsWith(Png)) return new DetectedFileType(".png", "image/png");
        return null;
    }

    /// <summary>Returns null when valid, otherwise an error message.</summary>
    public static string? Validate(string originalFileName, ReadOnlySpan<byte> header, long sizeBytes, long maxBytes)
    {
        if (sizeBytes <= 0) return "The file is empty.";
        if (sizeBytes > maxBytes) return $"The file is larger than the {maxBytes / (1024 * 1024)} MB limit.";

        var ext = Path.GetExtension(originalFileName);
        if (string.IsNullOrEmpty(ext) || !AllowedExtensions.TryGetValue(ext, out var declaredType))
            return "Only PDF, JPG and PNG files are allowed.";

        var detected = Detect(header);
        if (detected == null) return "The file content is not a valid PDF, JPG or PNG.";
        if (detected.ContentType != declaredType) return $"The file extension ({ext}) does not match its content ({detected.Extension}).";
        return null;
    }
}
