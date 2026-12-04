namespace GTec.Application.Inventory;

/// <summary>Development fixture writes through the existing immutable Adjustment ledger. Not purchase/project posting.</summary>
public interface IInventoryTestOperationService
{
    bool IsEnabled { get; }
    Task<InventoryTestOperationResult> ReceiveAsync(InventoryTestReceiptRequest request, string? userId, CancellationToken ct = default);
    Task<InventoryTestOperationResult> IssueAsync(InventoryTestIssueRequest request, string? userId, CancellationToken ct = default);
}
public sealed record InventoryTestReceiptRequest(int ProductSkuId, int WarehouseLocationId, string InventoryStatus,
    decimal Quantity, decimal? UnitCost, string? SerialNumber, string Reason);
public sealed record InventoryTestIssueRequest(int InventoryBalanceId, decimal Quantity, string Reason);
public sealed record InventoryTestOperationResult(int TransactionId, int BalanceId, int LotId, string? Warning);
