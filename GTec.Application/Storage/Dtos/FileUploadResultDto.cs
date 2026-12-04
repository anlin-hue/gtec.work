namespace GTec.Application.Storage.Dtos
{
    public class FileUploadResultDto
    {
        public int FileMasterId { get; set; }

        public string OriginalFileName { get; set; } = string.Empty;

        public string StoredFileName { get; set; } = string.Empty;

        public string ObjectName { get; set; } = string.Empty;
    }
}
