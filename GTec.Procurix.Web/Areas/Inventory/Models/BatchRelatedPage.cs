namespace GTec.Procurix.Web.Areas.Inventory.Models;

public sealed record BatchRelatedPage(string Tab, int? BatchId, int? ItemId)
{
    public string Title => Tab switch
    {
        "review" => "物料比對",
        "trace" => "來源追溯",
        _ => "批次明細"
    };
}

public sealed record BatchRelatedHeader(BatchRelatedPage Page, string Description, (string Label, string? Url, string Icon)[] Tools);
