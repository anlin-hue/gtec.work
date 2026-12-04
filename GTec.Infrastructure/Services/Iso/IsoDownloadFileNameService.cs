using System.Text;
using GTec.Application.Iso;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoDownloadFileNameService : IIsoDownloadFileNameService
    {
        private static readonly char[] InvalidFileNameChars = Path.GetInvalidFileNameChars();

        public string BuildStandardDocumentFileName(
            string? documentCode,
            string? documentName,
            string? versionNo,
            DateTime? publishDate,
            string? sourceFileName)
        {
            var code = NormalizeSegment(documentCode, "ISO文件編號");
            var name = NormalizeSegment(documentName, "文件名稱");
            var version = NormalizeSegment(versionNo, "1");
            var dateText = (publishDate ?? DateTime.Today).ToString("yyyyMMdd");
            var extension = NormalizeExtension(sourceFileName);

            return EnsureMaxLength($"{code}-{name}-{version}-{dateText}{extension}");
        }

        public string BuildRecordDocumentFileName(
            string? formCode,
            string? formName,
            string? referenceType,
            string? referenceNo,
            string? projectNo,
            string? departmentCode,
            string? employeeNo,
            DateTime? recordDate,
            int sequenceNo,
            string? sourceFileName)
        {
            var code = NormalizeSegment(formCode, "表單代號");
            var name = NormalizeSegment(formName, "表單名稱");
            var ownership = BuildOwnershipSegment(referenceType, referenceNo, projectNo, departmentCode, employeeNo);
            var dateText = (recordDate ?? DateTime.Today).ToString("yyyyMMdd");
            var sequenceText = Math.Max(sequenceNo, 1).ToString("000");
            var extension = NormalizeExtension(sourceFileName);

            return EnsureMaxLength($"{code}-{name}-{ownership}-{dateText}-{sequenceText}{extension}");
        }

        private static string BuildOwnershipSegment(string? referenceType, string? referenceNo, string? projectNo, string? departmentCode, string? employeeNo)
        {
            var type = (referenceType ?? string.Empty).Trim();
            var reference = (referenceNo ?? string.Empty).Trim();
            var project = (projectNo ?? string.Empty).Trim();
            var department = (departmentCode ?? string.Empty).Trim();
            var employee = (employeeNo ?? string.Empty).Trim();

            if (!string.IsNullOrWhiteSpace(project) || type.Equals("Project", StringComparison.OrdinalIgnoreCase))
            {
                return NormalizeSegment($"專案編號{FirstNonEmpty(project, reference, "GENERAL")}", "專案編號GENERAL");
            }

            if (type.Equals("HR", StringComparison.OrdinalIgnoreCase) ||
                type.Equals("Employee", StringComparison.OrdinalIgnoreCase) ||
                type.Equals("EmployeeNo", StringComparison.OrdinalIgnoreCase) ||
                !string.IsNullOrWhiteSpace(employee))
            {
                return NormalizeSegment($"員工編號{FirstNonEmpty(employee, reference, "GENERAL")}", "員工編號GENERAL");
            }

            if (type.Equals("Department", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrWhiteSpace(department))
            {
                return NormalizeSegment($"部門編號{FirstNonEmpty(reference, department, "GENERAL")}", "部門編號GENERAL");
            }

            if (!string.IsNullOrWhiteSpace(reference))
            {
                return NormalizeSegment(reference, "GENERAL");
            }

            return "GENERAL";
        }

        private static string FirstNonEmpty(params string[] values)
        {
            foreach (var value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }

            return string.Empty;
        }

        private static string NormalizeSegment(string? value, string fallback)
        {
            var text = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
            var builder = new StringBuilder(text.Length);

            foreach (var ch in text)
            {
                if (InvalidFileNameChars.Contains(ch))
                {
                    continue;
                }

                builder.Append(ch);
            }

            var result = builder.ToString().Trim();
            return string.IsNullOrWhiteSpace(result) ? fallback : result;
        }

        private static string NormalizeExtension(string? sourceFileName)
        {
            var extension = Path.GetExtension(sourceFileName ?? string.Empty);
            if (string.IsNullOrWhiteSpace(extension))
            {
                return string.Empty;
            }

            return NormalizeSegment(extension, string.Empty);
        }

        private static string EnsureMaxLength(string fileName)
        {
            if (fileName.Length <= 240)
            {
                return fileName;
            }

            var extension = Path.GetExtension(fileName);
            var nameWithoutExtension = Path.GetFileNameWithoutExtension(fileName);
            var maxNameLength = Math.Max(1, 240 - extension.Length);
            return $"{nameWithoutExtension[..Math.Min(nameWithoutExtension.Length, maxNameLength)]}{extension}";
        }
    }
}
