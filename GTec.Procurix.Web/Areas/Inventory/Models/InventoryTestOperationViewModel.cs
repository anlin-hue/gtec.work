using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
namespace GTec.Procurix.Web.Areas.Inventory.Models;
public sealed class InventoryTestOperationViewModel
{
    public string Operation { get; set; } = "Receive";
    [Display(Name="SKU")] public int ProductSkuId { get; set; }
    [Display(Name="儲位")] public int WarehouseLocationId { get; set; }
    [Display(Name="庫存狀態")] public string InventoryStatus { get; set; } = "Available";
    [Display(Name="測試庫存餘額")] public int InventoryBalanceId { get; set; }
    [Display(Name="數量（SKU 基本單位）")] public decimal Quantity { get; set; } = 1;
    [Display(Name="單位成本")] public decimal? UnitCost { get; set; }
    [Display(Name="序號"),StringLength(100)] public string? SerialNumber { get; set; }
    [Display(Name="測試原因"),Required,StringLength(900)] public string Reason { get; set; } = "637 integration test";
    public List<SelectListItem> Skus { get; set; } = [];
    public List<SelectListItem> Locations { get; set; } = [];
    public List<SelectListItem> Balances { get; set; } = [];
    public bool RequireInitialOpening { get; set; }
}
