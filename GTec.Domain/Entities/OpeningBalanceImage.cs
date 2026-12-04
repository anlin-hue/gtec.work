namespace GTec.Domain.Entities;
public sealed class OpeningBalanceImage
{
    public int Id {get;set;}
    public int OpeningBalanceBatchId {get;set;}
    public int FileMasterId {get;set;}
    public int SortOrder {get;set;}
    public string Status {get;set;}=GTec.Domain.Inventory.OpeningImageStatus.PendingRecognition;
    public string? ClientUploadId {get;set;}
    public DateTime? CapturedAt {get;set;}
    public string? ContentSha256 {get;set;}
    public string? RecognitionToken {get;set;}
    public DateTime? RecognitionExpiresAt {get;set;}
    public DateTime? RecognizedAt {get;set;}
    public string? RecognitionError {get;set;}
    public string? Provider {get;set;}
    public string? Model {get;set;}
    public string? ExecutionSummaryJson {get;set;}
    public DateTime? ImportedAt {get;set;}
    public string? ImportedBy {get;set;}
    public byte[] RowVersion {get;set;}=null!;
    public DateTime CreatedAt {get;set;}
    public string? CreatedBy {get;set;}
    public DateTime? UpdatedAt {get;set;}
    public string? UpdatedBy {get;set;}
}
public sealed class OpeningBalanceImageCandidate
{
    public int Id {get;set;}
    public int OpeningBalanceImageId {get;set;}
    public int SourceSequence {get;set;}
    public string? Sku {get;set;}
    public string? ItemName {get;set;}
    public string? Specification {get;set;}
    public string? Warehouse {get;set;}
    public string? Location {get;set;}
    public string? Quantity {get;set;}
    public string? Unit {get;set;}
    public string? Cost {get;set;}
    public string? Lot {get;set;}
    public string? Serial {get;set;}
    public string? Remark {get;set;}
    public string? RecognitionNote {get;set;}
    public string? OriginalValuesJson {get;set;}
    public decimal? Confidence {get;set;}
    public bool RequiresReview {get;set;}
    public bool IsReviewed {get;set;}
    public bool IsExcluded {get;set;}
    public int? OpeningBalanceItemId {get;set;}
    public byte[] RowVersion {get;set;}=null!;
    public DateTime CreatedAt {get;set;}
    public string? CreatedBy {get;set;}
    public DateTime? UpdatedAt {get;set;}
    public string? UpdatedBy {get;set;}
}
