namespace GTec.Application.Storage
{
    public class StorageOptions
    {
        public string Provider { get; set; } = "GoogleCloudStorage";

        public string ProjectId { get; set; } = string.Empty;

        public string BucketName { get; set; } = string.Empty;

        public string EnvironmentPrefix { get; set; } = string.Empty;

        public int SignedUrlExpirationMinutes { get; set; } = 10;
    }
}
