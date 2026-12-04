namespace GTec.Application.Storage.Dtos
{
    public class CloudStorageObjectDto
    {
        public string Name { get; set; } = string.Empty;

        public string FileName { get; set; } = string.Empty;

        public string ContentType { get; set; } = string.Empty;

        public string SizeText { get; set; } = "0";

        public DateTime? UpdatedAt { get; set; }
    }
}
