namespace GTec.Application.GeneralAssets.Dtos
{
    public class SoftwareAssetImportBatchDto
    {
        public int Id { get; set; }
        public string SourceFileName { get; set; } = string.Empty;
        public string StatusCode { get; set; } = string.Empty;
        public string StatusName { get; set; } = string.Empty;
        public int TotalRows { get; set; }
        public int ReadyRows { get; set; }
        public int InvalidRows { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ValidatedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public IReadOnlyList<SoftwareAssetImportRowDto> Rows { get; set; } = Array.Empty<SoftwareAssetImportRowDto>();
    }
}
