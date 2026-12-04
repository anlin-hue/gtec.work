namespace GTec.Procurix.Web.Inventory.Lookup;

public sealed record GalleryPhoto(long Id, string Url, string Label, bool Primary, string? ContentType = null);

public sealed record PhotoGalleryView(string Id, IReadOnlyList<GalleryPhoto> Photos,
    string? UploadUrl = null, string? ChangeUrl = null, int? WarehouseId = null)
{
    public const int ProductCaptionLimit = 200;

    public IReadOnlyList<long>? SortOrder { get; init; }
}
