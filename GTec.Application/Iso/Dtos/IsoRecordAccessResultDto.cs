namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordAccessResultDto
    {
        public int? RecordDocumentId { get; set; }
        public int? SourceDocumentId { get; set; }
        public bool CanView { get; set; }
        public bool CanDownload { get; set; }
        public bool CanCreate { get; set; }
        public bool CanEdit { get; set; }
        public bool CanVoid { get; set; }
        public bool CanManagePermission { get; set; }
        public string? Reason { get; set; }
    }
}
