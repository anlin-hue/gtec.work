using GTec.Domain.Entities;
namespace GTec.Application.Inventory;

public sealed record MaterialSource(string? Sku,string? Name,string? Specification,string? Unit,string? Brand=null,string? Model=null);
public sealed class MaterialMaster
{
    public int Id {get;set;}
    public int ProductId {get;set;}
    public int UnitId {get;set;}
    public string Code {get;set;}="";
    public string ProductCode {get;set;}="";
    public string Name {get;set;}="";
    public string? SkuName {get;set;}
    public string? Specification {get;set;}
    public string Unit {get;set;}="";
    public string UnitName {get;set;}="";
    public string? Symbol {get;set;}
    public string? Barcode {get;set;}
    public string? ManufacturerPartNumber {get;set;}
    public string? Brand {get;set;}
    public string? Model {get;set;}
    public bool Active {get;set;}
    public bool StockItem {get;set;}
    public bool Used {get;set;}
    public MaterialSource Source=>new(Code,Name,Specification,Unit,Brand,Model);
}
public sealed record MaterialCandidate(MaterialMaster Item,string Risk,decimal Score,IReadOnlyList<string> Reasons);
public sealed class MaterialMatch
{
    public string Fingerprint {get;set;}="";
    public string Risk {get;set;}="None";
    public int? ResolvedSkuId {get;set;}
    public int CandidateCount {get;set;}
    public bool NeedsReview {get;set;}
    public string? Decision {get;set;}
    public List<string> Messages {get;set;}=[];
    public IReadOnlyList<MaterialCandidate> Candidates {get;set;}=[];
}
public sealed record MaterialWorkspace(IReadOnlyList<MaterialMaster> Masters,IReadOnlyList<ProductSkuSourceAlias> Aliases,IReadOnlyList<OpeningMaterialDecision> Decisions);
public interface IMaterialMatchingService
{
    Task<MaterialWorkspace> LoadAsync(int? batchId,CancellationToken ct=default);
    MaterialMatch Match(MaterialWorkspace workspace,MaterialSource source,string kind,string reference,int? currentSkuId=null);
}
public sealed class MaterialReviewContext
{
    public string Kind {get;set;}="Master";
    public int Id {get;set;}
    public int RowNumber {get;set;}
    public string? Token {get;set;}
    public int? BatchPage {get;set;}
    public int? BatchPageSize {get;set;}
    public string? BatchFilter {get;set;}
}
public sealed class MaterialReviewPage
{
    public MaterialReviewContext Context {get;set;}=new();
    public MaterialSource Source {get;set;}=new(null,null,null,null);
    public MaterialSource? OriginalSource {get;set;}
    public string OriginalSourceLabel {get;set;}="未記錄";
    public MaterialMaster? CurrentSku {get;set;}
    public string Reference {get;set;}="";
    public string Version {get;set;}="";
    public int? BatchId {get;set;}
    public int? CurrentSkuId {get;set;}
    public bool ReadOnly {get;set;}
    public bool TerminalBatch {get;set;}
    public MaterialMatch Match {get;set;}=new();
    public IReadOnlyList<MaterialMaster> SearchResults {get;set;}=[];
    public IReadOnlyList<OpeningMaterialDecision> History {get;set;}=[];
    public IReadOnlyList<MaterialCleanupChange> Cleanup {get;set;}=[];
}
public sealed record MaterialCleanupChange(string Field,string? Before,string? After);
public sealed record MaterialListRow(MaterialMaster Item,MaterialMatch Match);
public sealed record MaterialListPage(IReadOnlyList<MaterialListRow> Rows,int Total,int Page,string? Keyword);
public interface IMaterialReviewService
{
    Task<MaterialListPage> ListAsync(string? keyword,int page,bool onlySuspected,CancellationToken ct=default);
    Task<MaterialReviewPage> ReviewAsync(MaterialReviewContext context,string userId,string? search=null,CancellationToken ct=default);
    Task<bool> IsTerminalBatchSourceAsync(MaterialReviewContext context,CancellationToken ct=default);
    Task DecideAsync(MaterialReviewContext context,string version,string decision,int? targetSkuId,string targetHash,bool saveAlias,string userId,CancellationToken ct=default);
    Task CleanupAsync(MaterialReviewContext context,string version,bool confirmed,string userId,CancellationToken ct=default);
    Task SetAliasActiveAsync(int id,string version,bool active,string userId,CancellationToken ct=default);
    Task<IReadOnlyList<ProductSkuSourceAlias>> AliasesAsync(int page,CancellationToken ct=default);
}
