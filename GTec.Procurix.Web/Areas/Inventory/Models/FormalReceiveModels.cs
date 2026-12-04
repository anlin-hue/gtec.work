using GTec.Domain.Entities;
namespace GTec.Procurix.Web.Areas.Inventory.Models;
public sealed record FormalReceiveLine(int ItemId,int? TransactionId,int? DraftId,string? ItemCode,string? ItemName,string? Specification,
    decimal Quantity,string? Unit,string? Location,string? Bin,string? SourceType,string? ConvertedBy,DateTime? ConvertedAt,int? SessionId,string? SessionName);
public sealed record FormalReceiveDocument(OpeningBalanceBatch Batch,string Warehouse,IReadOnlyList<FormalReceiveLine> Rows);
public sealed record FormalHandwrittenSource(int RowId,int RowNo,int PageId,int PageNo,int FileId,string Filename,int PhotoId,int? ExecutionId);
public sealed record FormalReceiveTrace(CaptureDraftFormalReceiveLink Link,InventoryCaptureDraft? Draft,InventoryCaptureSession? Session,
    IReadOnlyList<InventoryCapturePhoto> Photos,IReadOnlyList<FormalHandwrittenSource> Handwritten,IReadOnlyList<InventoryCaptureAiExecution> Ai,
    IReadOnlyList<CaptureDraftRelation> Relations,IReadOnlyList<StatusLog> History);
