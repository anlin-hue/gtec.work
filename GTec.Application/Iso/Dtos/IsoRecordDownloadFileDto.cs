using GTec.Application.Storage.Dtos;

namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDownloadFileDto
    {
        public CloudStorageDownloadResult File { get; set; } = new CloudStorageDownloadResult();
        public int RecordDocumentId { get; set; }
        public int RecordDocumentVersionId { get; set; }
        public int FileMasterId { get; set; }
        public string DownloadFileName { get; set; } = string.Empty;
    }
}
