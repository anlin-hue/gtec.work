namespace GTec.Domain.Entities;

// Small, expiring import session; does not own inventory or create a second opening model.
public class OpeningBalanceExcelImport
{
    public int Id {get;set;}
    public int OpeningBalanceBatchId {get;set;}
    public int? SourceDocumentId {get;set;}
    public string SessionKey {get;set;}=null!;
    public string OriginalFileName {get;set;}=null!;
    public string? WorksheetName {get;set;}
    public int? HeaderRow {get;set;}
    public string Status {get;set;}="Uploaded";
    public int Revision {get;set;}
    public string? DataJson {get;set;}
    public string? MappingJson {get;set;}
    public int TotalRows {get;set;}
    public int ImportedRows {get;set;}
    public int WarningRows {get;set;}
    public int ErrorRows {get;set;}
    public DateTime ExpiresAt {get;set;}
    public DateTime? ImportedAt {get;set;}
    public byte[] RowVersion {get;set;}=null!;
    public DateTime CreatedAt {get;set;}
    public string CreatedBy {get;set;}=null!;
    public DateTime? UpdatedAt {get;set;}
    public string? UpdatedBy {get;set;}
}
