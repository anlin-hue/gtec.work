using GTec.Procurix.Web.Areas.Inventory.Models;
using GTec.Procurix.Web.Inventory;
using Microsoft.Extensions.Localization;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
namespace GTec.Procurix.Web.Infrastructure.Pdf;
public sealed class InventoryReceivePdfGenerator(VendorDiscoveryPdfGenerator shared,IStringLocalizer<InventoryResource> text)
{
    private static readonly Lazy<bool> WindowsReceiptFont = new(() =>
    {
        if (!OperatingSystem.IsWindows()) return false;
        var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        foreach (var name in new[] { "msjh.ttc", "msjhbd.ttc" })
        {
            var path = Path.Combine(fonts, name);
            if (File.Exists(path)) FontManager.RegisterFontFromFile(path);
        }
        return true;
    });

    public byte[] Generate(FormalReceiveDocument model)
    {
        shared.EnsureQuestPdfConfigured();
        _ = WindowsReceiptFont.Value;
        string T(string key)=>text["Receive."+key].Value;
        return Document.Create(doc=>doc.Page(page=>{
            page.Size(PageSizes.A4.Landscape());page.Margin(24);
            page.DefaultTextStyle(x=>x.FontSize(9).FontFamily(VendorDiscoveryPdfGenerator.ResolveFontFamily()));
            page.Header().Column(c=>{
                c.Item().Text(T("Title")).FontSize(18).Bold();
                c.Item().Text($"{model.Batch.BatchCode} · {model.Batch.OpeningDate:yyyy-MM-dd} · {model.Warehouse}");
                c.Item().Text($"{T("ReceiptSource")}: {model.Batch.BatchType} · {T("Operator")}: {model.Batch.PostedBy} · {model.Batch.Status}");
            });
            page.Content().PaddingVertical(12).Table(table=>{
                table.ColumnsDefinition(c=>{c.RelativeColumn(2);c.RelativeColumn(2);c.RelativeColumn();c.RelativeColumn();c.RelativeColumn(2);c.RelativeColumn();c.RelativeColumn(2);});
                table.Header(h=>{foreach(var label in new[]{"Item","Specification","Quantity","Unit","Location","Bin","Session"})h.Cell().BorderBottom(1).Padding(5).Text(T(label)).Bold();});
                foreach(var row in model.Rows)
                {
                    foreach(var value in new[]{row.ItemCode+" / "+row.ItemName,row.Specification,row.Quantity.ToString("0.####"),row.Unit,row.Location,row.Bin??T("Loose"),row.SessionName})
                        table.Cell().BorderBottom(.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(value??"—");
                }
            });
            page.Footer().Row(row=>{row.RelativeItem().Text($"{T("Count")}: {model.Rows.Count}");row.RelativeItem().AlignRight().Text(t=>{t.CurrentPageNumber();t.Span(" / ");t.TotalPages();});});
        })).GeneratePdf();
    }
}
