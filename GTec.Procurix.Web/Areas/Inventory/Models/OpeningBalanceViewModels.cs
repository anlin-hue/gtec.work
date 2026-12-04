using System.ComponentModel.DataAnnotations;
namespace GTec.Procurix.Web.Areas.Inventory.Models;

public sealed record OpeningSourceDeletionModel(int BatchId,int DocumentId,string FileName)
{
    public IReadOnlyList<int> DraftIds { get; set; } = [];
    public string Version { get; set; } = "";
}
public sealed record OpeningArchivedCleanup(int BatchId,int DocumentId,string FileName);
public sealed record OpeningReplacementOption(int DocumentId,string FileName,string Version);
public sealed class OpeningBatchEditModel
{
    public int Id {get;set;}
    [Display(Name="Inventory.BatchNumber"),StringLength(80,ErrorMessage="Validation.StringLength")] public string Code {get;set;}="";
    [Display(Name="Inventory.BatchNameLabel"),Required(ErrorMessage="Validation.Required"),StringLength(200,ErrorMessage="Validation.StringLength")] public string Name {get;set;}="";
    [Range(1,int.MaxValue,ErrorMessage="請選擇倉庫。")] public int WarehouseId {get;set;}
    public string WarehouseText {get;set;}="";
    public string Type {get;set;}=GTec.Domain.Inventory.InventoryCodes.General;
    [Display(Name="Inventory.ReceiptDate"),Required(ErrorMessage="Validation.Required")] public string Date {get;set;}=DateTime.Today.ToString("yyyy-MM-dd");
    [StringLength(1000)] public string? Remarks {get;set;}
    public string Version {get;set;}="";
    public bool IsCreatePage {get;set;}
    public bool NameCustomized {get;set;}
    public string NextStep {get;set;}="basic";
}
public sealed class OpeningItemEditModel
{
    public int Id {get;set;}
    public int BatchId {get;set;}
    public int WarehouseId {get;set;}
    public string BatchCode {get;set;}="";
    public string WarehouseText {get;set;}="";
    [Required] public int? ProductSkuId {get;set;}
    public string SkuText {get;set;}="";
    [Required] public int? LocationId {get;set;}
    public int? BinId {get;set;}
    public string BinText {get;set;}="";
    public string LocationText {get;set;}="";
    public string UnitText {get;set;}="";
    public string Specification {get;set;}="";
    public decimal Available {get;set;}=1;
    public decimal PendingInspection {get;set;}
    public decimal Damaged {get;set;}
    public decimal Scrap {get;set;}
    public decimal? UnitCost {get;set;}
    [StringLength(100)] public string? SerialNumber {get;set;}
    [StringLength(1000)] public string? Remark {get;set;}
    public string Version {get;set;}="";
}

public sealed class OpeningTraceModel
{
    public GTec.Domain.Entities.OpeningBalanceBatch Batch {get;set;}=new();
    public GTec.Application.Inventory.OpeningItemRow Row {get;set;}=new();
    public string Warehouse {get;set;}="";
    public string? FormalSourceType {get;set;}
    public bool CanViewCapture {get;set;}
    public GTec.Domain.Entities.OpeningBalanceExcelImport? ExcelSource {get;set;}
    public GTec.Domain.Entities.OpeningBalanceSourceRow? SourceRow {get;set;}
    public string? SourceDocumentType {get;set;}
    public string? SourceDocumentFileName {get;set;}
    public IReadOnlyList<OpeningTraceImage> ImageSources {get;set;}=[];
    public IReadOnlyList<GTec.Domain.Entities.InventoryTransaction> Ledger {get;set;}=[];
    public IReadOnlyList<GTec.Domain.Entities.InventoryBalance> Balances {get;set;}=[];
}

public sealed class OpeningTraceImage
{
    public int ImageId {get;set;}
    public int CandidateId {get;set;}
    public int Sequence {get;set;}
    public string FileName {get;set;}="";
    public string Status {get;set;}="";
    public bool Pwa {get;set;}
    public DateTime? CapturedAt {get;set;}
    public DateTime UploadedAt {get;set;}
    public string? UploadedBy {get;set;}
}
