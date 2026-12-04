namespace GTec.Application.Inventory;

public sealed record OpeningExcelSheet(string Name,int FirstRow,int LastRow,int ColumnCount);
public sealed record OpeningExcelWorksheetSession(string Token,string Name);
public sealed record OpeningExcelOriginalRow(int Number,IReadOnlyList<string> Cells);
public sealed record OpeningExcelOriginalPage(int BatchId,int DocumentId,string Sheet,IReadOnlyList<string> Worksheets,
    int Page,int PageCount,int? FocusRow,IReadOnlyList<OpeningExcelOriginalRow> Rows);
public sealed record OpeningSourceValues(IReadOnlyList<string?> Raw,IReadOnlyDictionary<string,string?> Mapped);
public sealed record OpeningExcelColumn(int Number,string Header,string SuggestedTarget);
public sealed record OpeningExcelField(string Key,string Label);
public sealed class OpeningExcelMap
{
    public int Column {get;set;}
    public string Target {get;set;}="";
}
public sealed class OpeningExcelSessionView
{
    public string Token {get;set;}="";
    public int BatchId {get;set;}
    public string BatchCode {get;set;}="";
    public string FileName {get;set;}="";
    public string DocumentType {get;set;}="Excel";
    public int? SourceDocumentId {get;set;}
    public string SheetName {get;set;}="";
    public int? PageNumber {get;set;}
    public int HeaderRow {get;set;}
    public int Revision {get;set;}
    public IReadOnlyList<OpeningExcelSheet> Sheets {get;set;}=[];
    public IReadOnlyList<OpeningExcelWorksheetSession> OtherWorksheets {get;set;}=[];
    public IReadOnlyList<OpeningExcelColumn> Columns {get;set;}=[];
    public IReadOnlyList<OpeningExcelMap> Mapping {get;set;}=[];
}
public sealed class OpeningExcelPreviewRow
{
    public int RowNumber {get;set;}
    public int? SourceImageId {get;set;}
    public string? SourceImageName {get;set;}
    public string? RecognitionNote {get;set;}
    public MaterialSource? MaterialSource {get;set;}
    public string MaterialReference {get;set;}="";
    public MaterialMatch? MaterialMatch {get;set;}
    public int? MatchedSkuId {get;set;}
    public string Sku {get;set;}="";
    public string ItemName {get;set;}="";
    public string Specification {get;set;}="";
    public string Warehouse {get;set;}="";
    public string Location {get;set;}="";
    public string BinCode {get;set;}="";
    public string Quantity {get;set;}="";
    public string Unit {get;set;}="";
    public string Cost {get;set;}="";
    public string Lot {get;set;}="";
    public string Serial {get;set;}="";
    public string Remark {get;set;}="";
    public string Status {get;set;}="Error";
    public List<string> Messages {get;set;}=[];
    public CreateOpeningItemRequest? Request {get;set;}
}
public sealed class OpeningExcelPreview
{
    public OpeningExcelSessionView Session {get;set;}=new();
    public IReadOnlyList<OpeningExcelPreviewRow> Rows {get;set;}=[];
    public int ValidCount=>Rows.Count(x=>x.Status=="Valid");
    public int WarningCount=>Rows.Count(x=>x.Status=="Warning");
    public int ErrorCount=>Rows.Count(x=>x.Status=="Error");
}
public sealed record OpeningExcelImportResult(int BatchId,int Total,int Imported,int Warnings,int Errors,int Skipped);
public interface IOpeningExcelImportService
{
    byte[] CollectionTemplate();
    ExcelCollectionData ParseCollection(Stream file);
    Task<int> CollectAsync(string fileName,Stream file,string actor,CancellationToken ct=default);
    Task<ExcelCollectionPage> CollectionsAsync(string? keyword,int page,int size,CancellationToken ct=default);
    Task<ExcelCollectionSession> CollectionAsync(int id,CancellationToken ct=default);
    Task<GTec.Application.Storage.Dtos.CloudStorageDownloadResult> CollectionOriginalAsync(int id,string actor,CancellationToken ct=default);
    Task<byte[]> CollectionErrorsAsync(int id,CancellationToken ct=default);
    Task<OpeningExcelPreview> PreviewCandidatesAsync(int batchId,IReadOnlyList<OpeningImportCandidate> candidates,CancellationToken ct=default);
    Task<string> UploadAsync(int batchId,string fileName,Stream file,string userId,CancellationToken ct=default,bool allowDuplicate=false);
    Task<string> UploadPdfAsync(int batchId,string fileName,Stream file,string userId,string? provider,CancellationToken ct=default,bool allowDuplicate=false);
    Task<string> ParseSourceAsync(int batchId,int documentId,string userId,CancellationToken ct=default,string? provider=null);
    Task CancelSourceParseAsync(int batchId,int documentId,CancellationToken ct=default);
    Task<OpeningExcelOriginalPage> OriginalWorksheetAsync(Stream content,int batchId,int documentId,string? sheet,int page,int? focus,CancellationToken ct=default);
    Task<OpeningExcelSessionView> SessionAsync(string token,string userId,CancellationToken ct=default);
    Task ConfigureAsync(string token,string sheet,int headerRow,string userId,CancellationToken ct=default);
    Task SelectWorksheetsAsync(string token,IReadOnlyList<string> worksheets,string userId,CancellationToken ct=default);
    Task<OpeningExcelPreview> PreviewAsync(string token,IReadOnlyList<OpeningExcelMap>? mapping,string userId,CancellationToken ct=default);
    Task<OpeningExcelImportResult> ConfirmAsync(string token,int revision,bool includeWarnings,string userId,CancellationToken ct=default,
        int? replaceDocumentId=null,string? replaceVersion=null);
}
public static class OpeningExcelFields
{
    public static readonly IReadOnlyList<OpeningExcelField> All=[
        new("Sku","SKU / Item Code"),new("Name","品名"),new("Specification","規格"),new("Warehouse","倉庫"),
        new("Location","LocationCode / Level"),new("BinCode","BinCode"),new("Quantity","數量（SKU 基本單位）"),new("Unit","單位"),
        new("Cost","單位成本"),new("Lot","現場 Lot / 批號（來源說明）"),new("Serial","序號"),new("Remark","備註")];
}

// Transport/results for the existing Excel service; reuse Capture Session/Draft entities.
public sealed class ExcelCollectionRow
{
    public int SourceRowNumber {get;set;}
    public Dictionary<string,string> Raw {get;set;}=new();
    public Dictionary<string,string>? ErrorOriginalCells {get;set;}
    public decimal? ParsedQuantity {get;set;}
    public string ValidationStatus {get;set;}="Success";
    public List<ExcelCollectionIssue> Issues {get;set;}=[];
    public int? DraftId {get;set;}
}
public sealed record ExcelCollectionIssue(string Code,string Message,bool Blocking);
public sealed record ExcelCollectionDuplicate(int ImportId,string FileName,DateTime UploadedAt,string UploadedBy,string Status);
public sealed class ExcelCollectionData
{
    public string SourceType {get;set;}="Excel";
    public Dictionary<string,string> OriginalHeader {get;set;}=new();
    public List<ExcelCollectionRow> Rows {get;set;}=[];
    public List<ExcelCollectionIssue> FileErrors {get;set;}=[];
    public List<ExcelCollectionDuplicate> Duplicates {get;set;}=[];
    public int Total=>Rows.Count;
    public int Success=>Rows.Count(x=>x.ValidationStatus=="Success");
    public int Warning=>Rows.Count(x=>x.ValidationStatus=="Warning");
    public int Error=>Rows.Count(x=>x.ValidationStatus=="Error");
    public int Accepted=>Success+Warning;
}
public sealed record ExcelCollectionSession(int Id,int SessionId,string SessionCode,string FileName,string Hash,string UploadedBy,DateTime UploadedAt,string Status,ExcelCollectionData Data);
public sealed record ExcelCollectionPage(IReadOnlyList<ExcelCollectionSession> Rows,int Total,int Page,int Size);
