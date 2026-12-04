namespace GTec.Application.Common.Validation
{
    public sealed class FileUploadValidationPolicy
    {
        public FileUploadValidationPolicy(
            long maxFileSizeBytes,
            IReadOnlyCollection<string> allowedExtensions,
            IReadOnlyCollection<string> allowedContentTypes,
            string maxFileSizeText)
        {
            MaxFileSizeBytes = maxFileSizeBytes;
            AllowedExtensions = allowedExtensions;
            AllowedContentTypes = allowedContentTypes;
            MaxFileSizeText = maxFileSizeText;
        }

        public long MaxFileSizeBytes { get; }
        public IReadOnlyCollection<string> AllowedExtensions { get; }
        public IReadOnlyCollection<string> AllowedContentTypes { get; }
        public string MaxFileSizeText { get; }

        public static FileUploadValidationPolicy ProjectDocument { get; } = new(
            50L * 1024L * 1024L,
            new[]
            {
                ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
                ".txt", ".csv", ".jpg", ".jpeg", ".png", ".webp", ".gif",
                ".zip", ".7z", ".rar", ".dwg", ".dxf", ".ifc", ".rvt"
            },
            new[]
            {
                "application/pdf",
                "application/msword",
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                "application/vnd.ms-excel",
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "application/vnd.ms-powerpoint",
                "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                "text/plain",
                "text/csv",
                "image/jpeg",
                "image/png",
                "image/webp",
                "image/gif",
                "application/zip",
                "application/x-zip-compressed",
                "application/x-7z-compressed",
                "application/vnd.rar",
                "application/x-rar-compressed",
                "application/acad",
                "application/x-acad",
                "application/autocad_dwg",
                "application/dwg",
                "image/vnd.dwg",
                "application/octet-stream"
            },
            "50 MB");
    }
}
