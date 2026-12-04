using GTec.Application.Inventory.Capture;
namespace GTec.Procurix.Web.Areas.Inventory.Models;
public sealed class CaptureOfficeRow
{
 public int Id {get;set;} public int SessionId {get;set;} public string SessionName {get;set;}=""; public string SessionStatus {get;set;}=""; public string SessionVersion {get;set;}="";
 public string Status {get;set;}=""; public string AiStatus {get;set;}="None"; public string? AiResult {get;set;} public string? SuggestedItem {get;set;}
 public int? ItemId {get;set;} public string? ItemCode {get;set;} public string? ItemName {get;set;} public decimal? Quantity {get;set;} public int? UnitId {get;set;} public string? Unit {get;set;}
 public int? LocationId {get;set;} public string? Location {get;set;} public string? Bin {get;set;} public string? Responsible {get;set;} public string? ResponsibleName {get;set;}
 public string Source {get;set;}=""; public DateTime CapturedAt {get;set;} public DateTime? UpdatedAt {get;set;} public int? PhotoId {get;set;}
 public byte[] RowVersion {get;set;}=[]; public bool Missing {get;set;} public bool Errors {get;set;} public bool Ready {get;set;} public bool Excluded {get;set;} public bool Converted {get;set;} public bool Deleted {get;set;}
}
public sealed record CaptureOfficePage(CaptureOfficeFilter Filter, int Total, List<CaptureOfficeRow> Rows);
