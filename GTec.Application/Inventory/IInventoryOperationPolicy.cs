namespace GTec.Application.Inventory;

/// <summary>Shared gate for non-opening stock writes. Master data and read operations are not gated.</summary>
public interface IInventoryOperationPolicy
{
    Task<InventoryPolicyDecision> EvaluateAsync(int warehouseId, CancellationToken ct = default);
}
public sealed record InventoryPolicyDecision(bool HasInitialOpening, bool RequireInitialOpening)
{
    public bool CanOperate => HasInitialOpening || !RequireInitialOpening;
    public string? Warning => !HasInitialOpening && CanOperate ? "此倉庫尚未完成期初開帳；目前政策允許庫存異動。" : null;
    public void EnsureAllowed()
    {
        if (!CanOperate) throw new InvalidOperationException("此倉庫尚未完成期初開帳，目前政策禁止庫存異動。");
    }
}
public sealed class InventoryPolicyOptions
{
    public const string SectionName = "InventoryPolicy";
    public bool RequireInitialOpening { get; set; } = false;
    public bool EnableTestOperations { get; set; } = false;
}
