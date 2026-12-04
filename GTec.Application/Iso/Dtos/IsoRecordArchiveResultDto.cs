namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordArchiveResultDto
    {
        public int RecordDocumentId { get; set; }
        public int RecordDocumentVersionId { get; set; }
        public string RecordNo { get; set; } = string.Empty;
        public string VersionNo { get; set; } = string.Empty;
    }
}
