namespace GTec.Application.Iso.Dtos
{
    public class IsoDocumentDownloadFileDto
    {
        public int DocumentId { get; set; }
        public int DocumentVersionId { get; set; }
        public int FileMasterId { get; set; }
        public string DocumentCode { get; set; } = string.Empty;
        public string DocumentName { get; set; } = string.Empty;
        public string VersionNo { get; set; } = string.Empty;
        public string ObjectName { get; set; } = string.Empty;
        public string DownloadFileName { get; set; } = string.Empty;
    }
}
