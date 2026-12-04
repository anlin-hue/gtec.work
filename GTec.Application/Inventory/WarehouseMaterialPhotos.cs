using GTec.Application.Storage.Dtos;

namespace GTec.Application.Inventory;

public static class WarehouseMaterialPhotoPermissions
{
    public const string Manage = "Inventory.WarehouseMaterialPhotos.Manage";
}

public interface IWarehouseMaterialPhotoAccess
{
    Task<string> RequireAsync(int warehouseId, bool manage, CancellationToken ct);
}

public sealed record WarehousePhoto(long Id, bool IsPrimary, int SortOrder);
public sealed record WarehousePhotoUpload(Stream Content, string Name, string ContentType, long Size);
public sealed record WarehousePhotoUploadResult(int Index, long? Id, string? Error);

public interface IWarehouseMaterialPhotoService
{
    Task<IReadOnlyList<WarehousePhoto>> ListAsync(int warehouseId, int skuId, CancellationToken ct);
    Task<CloudStorageDownloadResult?> ReadAsync(int warehouseId, int skuId, long photoId, CancellationToken ct);
    Task<IReadOnlyList<WarehousePhotoUploadResult>> UploadAsync(int warehouseId, int skuId, IReadOnlyList<WarehousePhotoUpload> files, CancellationToken ct);
    Task ChangeAsync(int warehouseId, int skuId, string action, long photoId, long[]? order, CancellationToken ct);
}
