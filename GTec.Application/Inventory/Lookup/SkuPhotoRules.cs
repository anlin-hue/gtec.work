namespace GTec.Application.Inventory.Lookup;

public static class SkuPhotoRules
{
    public const int MaxActive = 5;
    public const long MaxBytes = 10 * 1024 * 1024;
    public static IReadOnlyList<string> Types { get; } = Array.AsReadOnly(new[] { "Front", "Side", "Back", "Connector", "Nameplate", "Packaging", "Other" });
    // Shared validation foundation for future writes; the database additionally guards concurrent writes.
    public static void Validate(string extension, string contentType, long size, int otherActiveCount,
        bool primary, bool otherPrimary, string? type, string? caption)
    {
        var mime = extension.ToLowerInvariant() switch { ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp", _ => null };
        if (mime == null || mime != contentType || size <= 0 || size > MaxBytes)
            throw new ArgumentException("Invalid SKU image format or size.");
        if (otherActiveCount < 0 || otherActiveCount >= MaxActive || primary && otherPrimary)
            throw new ArgumentException("SKU photo active/primary limit exceeded.");
        if (type != null && !Types.Contains(type) || caption?.Length > 500)
            throw new ArgumentException("Invalid SKU photo description.");
    }
}
