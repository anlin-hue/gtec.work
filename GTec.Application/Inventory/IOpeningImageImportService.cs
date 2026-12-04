using System.ComponentModel.DataAnnotations;
using GTec.Application.Storage.Dtos;
namespace GTec.Application.Inventory;

public sealed record OpeningVisionProvider(string Code,string Name,string Model);
public class OpeningImportCandidate
{
    public int RowNumber {get;set;}
    public int SourceSequence {get;set;}
    public int SourceImageId {get;set;}
    [DisplayFormat(ConvertEmptyStringToNull=false)]
    public string SourceImageName {get;set;}="";
    [DisplayFormat(ConvertEmptyStringToNull=false)]
    public string Sku {get;set;}="";
    [DisplayFormat(ConvertEmptyStringToNull=false)]
    public string ItemName {get;set;}="";
    [DisplayFormat(ConvertEmptyStringToNull=false)]
    public string Specification {get;set;}="";
    [DisplayFormat(ConvertEmptyStringToNull=false)]
    public string Warehouse {get;set;}="";
    [DisplayFormat(ConvertEmptyStringToNull=false)]
    public string Location {get;set;}="";
    [DisplayFormat(ConvertEmptyStringToNull=false)]
    public string Quantity {get;set;}="";
    [DisplayFormat(ConvertEmptyStringToNull=false)]
    public string Unit {get;set;}="";
    [DisplayFormat(ConvertEmptyStringToNull=false)]
    public string Cost {get;set;}="";
    [DisplayFormat(ConvertEmptyStringToNull=false)]
    public string Lot {get;set;}="";
    [DisplayFormat(ConvertEmptyStringToNull=false)]
    public string Serial {get;set;}="";
    [DisplayFormat(ConvertEmptyStringToNull=false)]
    public string Remark {get;set;}="";
    [DisplayFormat(ConvertEmptyStringToNull=false)]
    public string RecognitionNote {get;set;}="";
    public decimal? Confidence {get;set;}
    public bool RequiresReview {get;set;}
}
public sealed class OpeningImageCandidateEdit:OpeningImportCandidate
{
    public int Id {get;set;}
    public string Version {get;set;}="";
    public bool IsExcluded {get;set;}
}
public sealed record OpeningImageSelection(int Id,string Version);
public sealed class OpeningImageSummary
{
    public int Id {get;set;}
    public string FileName {get;set;}="";
    public int SortOrder {get;set;}
    public DateTime UploadedAt {get;set;}
    public string? UploadedBy {get;set;}
    public string Status {get;set;}="";
    public string Version {get;set;}="";
    public int CandidateCount {get;set;}
    public int ImportedCount {get;set;}
    public string? Error {get;set;}
    public string? Provider {get;set;}
    public string? Model {get;set;}
    public string? ExecutionSummaryJson {get;set;}
}
public sealed class OpeningImagePage
{
    public int BatchId {get;set;}
    public string BatchCode {get;set;}="";
    public string BatchStatus {get;set;}="";
    public int TotalImages {get;set;}
    public string? Keyword {get;set;}
    public string? StatusFilter {get;set;}
    public int Page {get;set;}=1;
    public IReadOnlyList<OpeningImageSummary> Images {get;set;}=[];
    public IReadOnlyList<OpeningVisionProvider> Providers {get;set;}=[];
}
public sealed class OpeningImagePreviewRow
{
    public OpeningImageCandidateEdit Candidate {get;set;}=new();
    public OpeningExcelPreviewRow Validation {get;set;}=new();
    public bool IsReviewed {get;set;}
    public int? OpeningBalanceItemId {get;set;}
}
public sealed class OpeningImagePreview
{
    public int BatchId {get;set;}
    public string BatchCode {get;set;}="";
    public bool ReadOnly {get;set;}
    public IReadOnlyList<OpeningImageSelection> Images {get;set;}=[];
    public IReadOnlyList<OpeningImagePreviewRow> Rows {get;set;}=[];
}
public sealed class OpeningImageRecognitionResult
{
    public int ImageId {get;set;}
    public bool Success {get;set;}
    public int CandidateCount {get;set;}
    public string Message {get;set;}="";
    public string Status {get;set;}="";
    public object? Execution {get;set;}
}
public sealed record OpeningImageImportResult(int BatchId,int Images,int Imported,int Excluded,int Warnings);
public sealed record OpeningImageAiResult(IReadOnlyList<OpeningImportCandidate> Rows,string Provider,string Model,string ExecutionSummaryJson);
public interface IOpeningImageAiRecognizer
{
    Task<IReadOnlyList<OpeningVisionProvider>> ProvidersAsync(CancellationToken ct=default);
    Task<OpeningImageAiResult> RecognizeAsync(string provider,int batchId,int imageId,byte[] image,string contentType,CancellationToken ct=default);
}
public interface IOpeningImageImportService
{
    Task<OpeningImagePage> ListAsync(int batchId,int page=1,CancellationToken ct=default,string? keyword=null,string? status=null);
    Task<int> UploadAsync(int batchId,string fileName,Stream content,string userId,CancellationToken ct=default,bool allowDuplicate=false);
    Task<int> UploadCaptureAsync(int batchId,int warehouseId,string clientUploadId,DateTimeOffset capturedAt,string fileName,Stream content,string userId,CancellationToken ct=default);
    Task<CloudStorageDownloadResult> ReadImageAsync(int batchId,int imageId,CancellationToken ct=default,
        string? actor=null,string? ipAddress=null,string? userAgent=null);
    Task<IReadOnlyList<OpeningImageRecognitionResult>> RecognizeAsync(int batchId,IReadOnlyList<int> images,string provider,bool replaceResults,string userId,CancellationToken ct=default);
    Task<OpeningImagePreview> PreviewAsync(int batchId,IReadOnlyList<int> images,CancellationToken ct=default);
    Task SaveCandidatesAsync(int batchId,IReadOnlyList<OpeningImageCandidateEdit> candidates,string userId,CancellationToken ct=default);
    Task<OpeningImageImportResult> ImportAsync(int batchId,IReadOnlyList<OpeningImageSelection> images,bool includeWarnings,bool confirmed,string userId,CancellationToken ct=default);
}
