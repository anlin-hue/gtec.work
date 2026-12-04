namespace GTec.Application.Storage.Dtos
{
    public class CloudStorageDownloadResult
    {
        public MemoryStream Content { get; set; } = new MemoryStream();

        public string ContentType { get; set; } = "application/octet-stream";

        public string FileName { get; set; } = "download";
    }
}
