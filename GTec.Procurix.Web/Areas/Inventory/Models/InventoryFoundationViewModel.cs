using System.ComponentModel.DataAnnotations;
namespace GTec.Procurix.Web.Areas.Inventory.Models;
public sealed class InventoryFoundationViewModel
{
    public string Mode { get; set; } = "Warehouse";
    [Display(Name="Inventory.WarehouseCode"),StringLength(30)] public string? WarehouseCode { get; set; }
    [Display(Name="Inventory.WarehouseName"),StringLength(150)] public string? WarehouseName { get; set; }
    [Display(Name="Inventory.WarehouseId")] public int WarehouseId { get; set; }
    [Display(Name="Inventory.ParentLocationId")] public int? ParentLocationId { get; set; }
    [Display(Name="Inventory.LocationType")] public string LocationType { get; set; } = "Zone";
    [Display(Name="Inventory.SegmentCode"),StringLength(30)] public string? SegmentCode { get; set; }
    [Display(Name="Inventory.LocationName"),StringLength(150)] public string? LocationName { get; set; }
    [Display(Name="Inventory.BatchCode"),StringLength(80)] public string? BatchCode { get; set; }
    [Display(Name="Inventory.BatchName"),StringLength(200)] public string? BatchName { get; set; }
    [Display(Name="Inventory.BatchType")] public string BatchType { get; set; } = GTec.Domain.Inventory.InventoryCodes.General;
    [Display(Name="Inventory.OpeningDate")] public string OpeningDate { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");
}
