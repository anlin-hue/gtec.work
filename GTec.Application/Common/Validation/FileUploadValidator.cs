namespace GTec.Application.Common.Validation
{
    public static class FileUploadValidator
    {
        public static IReadOnlyList<string> Validate(
            string? fileName,
            string? contentType,
            long fileSizeBytes,
            FileUploadValidationPolicy policy,
            string displayName = "檔案")
        {
            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(fileName))
            {
                errors.Add($"{displayName}名稱不可為空白。");
                return errors;
            }

            var normalizedFileName = fileName.Trim();
            var safeFileName = Path.GetFileName(normalizedFileName);
            if (!string.Equals(normalizedFileName, safeFileName, StringComparison.Ordinal)
                || normalizedFileName.Contains('/')
                || normalizedFileName.Contains('\\'))
            {
                errors.Add($"{displayName}名稱不可包含路徑字元。");
            }

            if (fileSizeBytes <= 0)
            {
                errors.Add($"{displayName}大小不可為 0。");
            }

            if (fileSizeBytes > policy.MaxFileSizeBytes)
            {
                errors.Add($"{displayName}大小不可超過 {policy.MaxFileSizeText}。");
            }

            var extension = Path.GetExtension(safeFileName);
            if (string.IsNullOrWhiteSpace(extension))
            {
                errors.Add($"{displayName}必須包含副檔名。");
            }
            else if (!policy.AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            {
                errors.Add($"{displayName}格式不支援：{extension}。");
            }

            if (!string.IsNullOrWhiteSpace(contentType))
            {
                var normalizedContentType = contentType.Split(';', 2)[0].Trim();
                if (!policy.AllowedContentTypes.Contains(normalizedContentType, StringComparer.OrdinalIgnoreCase))
                {
                    errors.Add($"{displayName} Content-Type 不支援：{contentType}。");
                }
            }

            return errors;
        }

        public static void ThrowIfInvalid(
            string? fileName,
            string? contentType,
            long fileSizeBytes,
            FileUploadValidationPolicy policy,
            string displayName = "檔案")
        {
            var errors = Validate(fileName, contentType, fileSizeBytes, policy, displayName);
            if (errors.Count > 0)
            {
                throw new InvalidOperationException(string.Join(Environment.NewLine, errors));
            }
        }
    }
}
