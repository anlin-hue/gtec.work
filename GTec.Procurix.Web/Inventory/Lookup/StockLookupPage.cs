using GTec.Application.Inventory.Lookup;
namespace GTec.Procurix.Web.Inventory.Lookup;
public sealed record StockLookupPage(bool Mobile, string Kind, int? Id, StockHeader? Header, StockOptions Options,
    StockLookupFilter Filter, bool CanOpeningTrace, bool CanCaptureTrace, string UserKey, string BaseUrl)
{
    public string InitialAction { get; init; } = "Search";
}
