namespace GTec.Domain.Inventory;

public static class InventoryCodes
{
    // Logic/constraint vocabulary only. Names, order and dropdowns belong to cmn.CodeList.
    public const string ReceiptSourceCodeType = "INV_RECEIPT_SOURCE_TYPE";
    public const string General = "GENERAL";
    public const string Purchase = "PURCHASE";
    public const string Initial = "INITIAL";
    public const string Supplemental = "SUPPLEMENTAL";
    public const string Return = "RETURN";
    public const string AdjustmentSource = "ADJUSTMENT";
    public static readonly IReadOnlyList<string> BatchTypes = Array.AsReadOnly(new[] { General, Purchase, Initial, Supplemental, Return, AdjustmentSource });
    public static readonly IReadOnlyList<string> BatchStatuses = Array.AsReadOnly(new[] { "Draft", "Reviewing", "ReadyToPost", "Posted", "Reversed", "Cancelled" });
    public static readonly IReadOnlyList<string> ItemStatuses = Array.AsReadOnly(new[] { "Draft", "PendingReview", "Confirmed", "Excluded", "Posted" });
    public static readonly IReadOnlyList<string> ValidationStatuses = Array.AsReadOnly(new[] { "Valid", "Warning", "Blocking" });
    public static readonly IReadOnlyList<string> InventoryStatuses = Array.AsReadOnly(new[] { "Available", "PendingInspection", "Damaged", "Scrap" });
    public static readonly IReadOnlyList<string> LocationTypes = Array.AsReadOnly(new[] { "Zone", "Rack", "Level" });
    public const string BinNumberingDocType = "INV_BIN";
    public const string BinStatusCodeType = "INV_BIN_STATUS";
    public static class BinStatuses
    {
        public const string Unassigned = "Unassigned";
        public const string Active = "Active";
        public const string InTransit = "InTransit";
        public const string Retired = "Retired";
        public static readonly IReadOnlyList<string> All = Array.AsReadOnly(new[] { Unassigned, Active, InTransit, Retired });
    }
    public static readonly IReadOnlyList<string> TransactionTypes = Array.AsReadOnly(new[] { "OpeningBalance", "Receive", "Reversal", "Adjustment" });
    public static readonly IReadOnlyList<string> AiStatuses = Array.AsReadOnly(new[] { "Pending", "Completed", "Failed" });
}
