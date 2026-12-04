namespace GTec.Domain.Entities
{
    /// <summary>
    /// 軟體資產匯入批次。保存來源檔案、驗證統計及正式匯入狀態。
    /// </summary>
    public class SoftwareAssetImportBatch
    {
        public int Id { get; set; }
        public string SourceFileName { get; set; } = string.Empty;
        public string StatusCode { get; set; } = "STAGED";
        public int TotalRows { get; set; }
        public int ReadyRows { get; set; }
        public int InvalidRows { get; set; }
        public string? Remarks { get; set; }
        public long? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ValidatedAt { get; set; }
        public DateTime? CompletedAt { get; set; }

        public ICollection<SoftwareAssetImportRow> Rows { get; set; } = new List<SoftwareAssetImportRow>();
    }
}
