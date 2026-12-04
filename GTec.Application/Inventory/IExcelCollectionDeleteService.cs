namespace GTec.Application.Inventory;

public sealed record ExcelCollectionDeletePreview(bool CanDelete, string? Reason, int SessionId,
    int DraftCount, int ImportBatchCount, int ImportFileCount, string[] OriginalFilenames,
    int ReferencedFileCount, string Version);
public sealed class ExcelCollectionDeleteConflict(string message) : Exception(message);
public interface IExcelCollectionDeleteService
{
    Task<ExcelCollectionDeletePreview> PreviewAsync(int importId, CancellationToken ct = default);
    Task DeleteAsync(int importId, string version, string actor, string traceId, CancellationToken ct = default);
    Task<bool> RetryCleanupAsync(int auditId, string actor, string traceId, CancellationToken ct = default);
}
