using GTec.Application.Common.Models;
using GTec.Domain.Entities;
namespace GTec.Application.Inventory;
public sealed class OpeningBatchFilter
{
    public string? Keyword {get;set;}
    public int? WarehouseId {get;set;}
    public string? Status {get;set;}
    public string? Type {get;set;}
    public int PageIndex {get;set;}=1;
    public int PageSize {get;set;}=20;
}
public sealed class OpeningBatchListRow
{
    public int Id {get;set;}
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public string Warehouse {get;set;}="";
    public DateTime Date {get;set;}
    public string Type {get;set;}="";
    public string Status {get;set;}="";
    public int DetailCount {get;set;}
    public string QuantitySummary {get;set;}="";
    public string? CreatedBy {get;set;}
    public DateTime CreatedAt {get;set;}
    public string? PostedBy {get;set;}
    public DateTime? PostedAt {get;set;}
}
public sealed class OpeningItemRow
{
    public OpeningBalanceItem Item {get;set;}=new();
    public string? Sku {get;set;}
    public string? Product {get;set;}
    public string? Specification {get;set;}
    public string? Location {get;set;}
    public string? Bin {get;set;}
    public string? Unit {get;set;}
    public string? Lot {get;set;}
}
public sealed class OpeningBatchDetail
{
    public OpeningBalanceBatch Batch {get;set;}=new();
    public string Warehouse {get;set;}="";
    public string? CreatedBy {get;set;}
    public string? PostedBy {get;set;}
    public PagedResult<OpeningItemRow> Items {get;set;}=new();
    public string QuantitySummary {get;set;}="";
    public int IncludedCount {get;set;}
    public int ExcludedCount {get;set;}
    public int BlockingCount {get;set;}
    public int WarningCount {get;set;}
    public int PendingReviewCount {get;set;}
    public int LedgerCount {get;set;}
    public int BalanceCount {get;set;}
    public string? ItemFilter {get;set;}
    public string? DeleteVersion {get;set;}
    public IReadOnlyList<OpeningPlacementSummary> Placements {get;set;}=[];
    public bool CanEdit {get;set;}
    public bool CanConfirm {get;set;}
    public bool CanPost {get;set;}
    public bool CanDelete {get;set;}
    public IReadOnlyList<OpeningSourceDocumentSummary> SourceDocuments {get;set;}=[];
    public IReadOnlyList<OpeningVisionProvider> DocumentVisionProviders {get;set;}=[];
    public IReadOnlyList<OpeningBatchAuditSummary> AuditHistory {get;set;}=[];
}
public sealed record OpeningBatchAuditSummary(string Action,string? Actor,DateTime OccurredAt,string? Summary);
public sealed record OpeningPlacementSummary(string Location,string? Bin,int DraftCount);
public sealed record OpeningSourceDocumentSummary(int Id,string FileName,string Type,DateTime UploadedAt,int DraftCount,
    bool CleanupPending,string ParseStatus,string? ParseError,string? PreviewToken,int? ImageId);
public interface IInventoryOpeningQueryService
{
    Task<PagedResult<OpeningBatchListRow>> BatchesAsync(OpeningBatchFilter filter,CancellationToken ct=default);
    Task<OpeningBatchDetail?> DetailAsync(int id,int pageIndex=1,int pageSize=20,CancellationToken ct=default,string? itemFilter=null);
}
