using GTec.Application.Localization;

namespace GTec.Procurix.Web.Areas.Inventory.Models;

// Request-scoped database labels. No second display-name/ordering master in C#.
public sealed class InventoryCodeDisplay(ILocalizationLookupService lookup)
{
    public sealed record Option(string Code, string Name, bool Active);
    private IReadOnlyDictionary<string, List<Option>>? rows;
    public async Task LoadAsync(CancellationToken ct = default)
    {
        if (rows != null) return;
        var codes = await lookup.CodeListsAsync(new[] { "INV_RECEIPT_SOURCE_TYPE", "INV_OPENING_BATCH_STATUS",
            "INV_OPENING_ITEM_STATUS", "INV_INVENTORY_STATUS", "INV_VALIDATION_STATUS", "INV_LOCATION_TYPE" }, ct);
        rows = codes.GroupBy(x => x.CodeType).ToDictionary(x => x.Key,
            x => x.Select(c => new Option(c.Code, c.Name, c.IsActive)).ToList(), StringComparer.Ordinal);
    }
    public IEnumerable<Option> Options(string type) => rows != null && rows.TryGetValue(type, out var values)
        ? values.Where(x => x.Active) : Enumerable.Empty<Option>();
    private string Text(string type, string code) => rows != null && rows.TryGetValue(type, out var values)
        ? values.FirstOrDefault(x => x.Code == code)?.Name ?? code : code;
    public string Batch(string code) => Text("INV_OPENING_BATCH_STATUS", code);
    public string Type(string code) => Text("INV_RECEIPT_SOURCE_TYPE", code);
    public string Item(string code) => Text("INV_OPENING_ITEM_STATUS", code);
    public string Stock(string code) => Text("INV_INVENTORY_STATUS", code);
    public string Validation(string code) => code is "Valid" or "Warning" or "Blocking"
        ? Text("INV_VALIDATION_STATUS", code) : OpeningPresentation.Validation(code);
}
