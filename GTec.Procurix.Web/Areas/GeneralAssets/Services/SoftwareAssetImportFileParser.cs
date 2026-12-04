using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using GTec.Application.GeneralAssets.Dtos;
using Microsoft.AspNetCore.Http;

namespace GTec.Procurix.Web.Areas.GeneralAssets.Services
{
    public static class SoftwareAssetImportFileParser
    {
        private const long MaxFileSize = 10 * 1024 * 1024;
        private static readonly Regex EmailRegex = new(
            @"[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly IReadOnlyDictionary<string, string> HeaderAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["項次"] = "RowNumber",
                ["序號"] = "RowNumber",
                ["電腦名稱"] = "ComputerName",
                ["廠牌"] = "Brand",
                ["品牌"] = "Brand",
                ["型號"] = "ProductName",
                ["軟體名稱"] = "ProductName",
                ["產品名稱"] = "ProductName",
                ["財產編號"] = "AssetNo",
                ["資產編號"] = "AssetNo",
                ["發票號碼"] = "InvoiceNo",
                ["請採購單編號"] = "PurchaseRequestNo",
                ["採購單編號"] = "PurchaseRequestNo",
                ["購買日期"] = "PurchaseDate",
                ["項目"] = "ItemName",
                ["軟體序號"] = "LicenseKey",
                ["產品金鑰"] = "LicenseKey",
                ["授權序號"] = "LicenseKey",
                ["購買廠商"] = "VendorName",
                ["廠商"] = "VendorName",
                ["使用者"] = "AssignedUserText",
                ["使用人"] = "AssignedUserText",
                ["所在地點"] = "LocationText",
                ["地點"] = "LocationText",
                ["備註"] = "Remarks",
                ["管理員EMAIL"] = "AdministratorEmail",
                ["管理員E-MAIL"] = "AdministratorEmail",
                ["管理員帳號"] = "AdministratorEmail",
                ["專案編號"] = "ProjectNo"
            };

        public static async Task<IReadOnlyList<SoftwareAssetImportRowInputDto>> ParseAsync(
            IFormFile file,
            CancellationToken cancellationToken = default)
        {
            if (file == null || file.Length <= 0)
            {
                throw new InvalidOperationException("匯入檔案不可為空白。");
            }

            if (file.Length > MaxFileSize)
            {
                throw new InvalidOperationException("匯入檔案不可超過 10 MB。");
            }

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            IReadOnlyList<IReadOnlyList<string>> table;

            await using var stream = file.OpenReadStream();
            table = extension switch
            {
                ".xlsx" => ReadXlsx(stream),
                ".csv" => await ReadDelimitedAsync(stream, ',', cancellationToken),
                ".tsv" => await ReadDelimitedAsync(stream, '\t', cancellationToken),
                ".txt" => await ReadTextAutoAsync(stream, cancellationToken),
                _ => throw new InvalidOperationException("僅支援 .xlsx、.csv、.tsv 或 .txt 匯入檔案。")
            };

            return MapRows(table);
        }

        private static IReadOnlyList<SoftwareAssetImportRowInputDto> MapRows(
            IReadOnlyList<IReadOnlyList<string>> table)
        {
            if (table.Count == 0)
            {
                throw new InvalidOperationException("匯入檔案沒有資料。");
            }

            var headerRowIndex = -1;
            Dictionary<int, string>? mappings = null;
            for (var i = 0; i < Math.Min(table.Count, 20); i++)
            {
                var candidate = BuildHeaderMap(table[i]);
                if (candidate.Values.Contains("Brand")
                    && candidate.Values.Contains("ProductName")
                    && candidate.Count >= 3)
                {
                    headerRowIndex = i;
                    mappings = candidate;
                    break;
                }
            }

            if (headerRowIndex < 0 || mappings == null)
            {
                throw new InvalidOperationException("找不到有效的欄位標題，至少需要「廠牌」與「型號／軟體名稱」。");
            }

            var result = new List<SoftwareAssetImportRowInputDto>();
            for (var rowIndex = headerRowIndex + 1; rowIndex < table.Count; rowIndex++)
            {
                var row = table[rowIndex];
                if (row.All(string.IsNullOrWhiteSpace))
                {
                    continue;
                }

                string? Value(string field)
                {
                    var mapping = mappings.FirstOrDefault(x => x.Value == field);
                    if (string.IsNullOrWhiteSpace(mapping.Value) || mapping.Key < 0 || mapping.Key >= row.Count)
                    {
                        return null;
                    }

                    var value = row[mapping.Key]?.Trim();
                    return string.IsNullOrWhiteSpace(value) ? null : value;
                }

                var rowNumberText = Value("RowNumber");
                var rowNumber = int.TryParse(rowNumberText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedRowNumber)
                    ? parsedRowNumber
                    : rowIndex - headerRowIndex;

                var administratorEmail = Value("AdministratorEmail");
                if (string.IsNullOrWhiteSpace(administratorEmail))
                {
                    var mappedIndexes = mappings.Keys.ToHashSet();
                    administratorEmail = row
                        .Select((value, index) => new { value, index })
                        .Where(x => !mappedIndexes.Contains(x.index))
                        .Select(x => EmailRegex.Match(x.value ?? string.Empty))
                        .Where(x => x.Success)
                        .Select(x => x.Value)
                        .FirstOrDefault();
                }

                if (string.IsNullOrWhiteSpace(administratorEmail))
                {
                    var remarksEmail = EmailRegex.Match(Value("Remarks") ?? string.Empty);
                    administratorEmail = remarksEmail.Success ? remarksEmail.Value : null;
                }

                var item = new SoftwareAssetImportRowInputDto
                {
                    RowNumber = rowNumber,
                    ComputerName = Value("ComputerName"),
                    Brand = Value("Brand"),
                    ProductName = Value("ProductName"),
                    AssetNo = Value("AssetNo"),
                    InvoiceNo = Value("InvoiceNo"),
                    PurchaseRequestNo = Value("PurchaseRequestNo"),
                    PurchaseDate = NormalizeExcelDate(Value("PurchaseDate")),
                    ItemName = Value("ItemName"),
                    LicenseKey = Value("LicenseKey"),
                    VendorName = Value("VendorName"),
                    AssignedUserText = Value("AssignedUserText"),
                    LocationText = Value("LocationText"),
                    Remarks = Value("Remarks"),
                    AdministratorEmail = administratorEmail,
                    ProjectNo = Value("ProjectNo")
                };

                if (string.IsNullOrWhiteSpace(item.Brand)
                    && string.IsNullOrWhiteSpace(item.ProductName)
                    && string.IsNullOrWhiteSpace(item.ComputerName)
                    && string.IsNullOrWhiteSpace(item.LicenseKey)
                    && string.IsNullOrWhiteSpace(item.Remarks))
                {
                    continue;
                }

                result.Add(item);
            }

            if (result.Count == 0)
            {
                throw new InvalidOperationException("匯入檔案沒有可處理的資料列。");
            }

            return result;
        }

        private static Dictionary<int, string> BuildHeaderMap(IReadOnlyList<string> row)
        {
            var result = new Dictionary<int, string>();
            for (var i = 0; i < row.Count; i++)
            {
                var normalized = NormalizeHeader(row[i]);
                if (HeaderAliases.TryGetValue(normalized, out var field) && !result.ContainsValue(field))
                {
                    result[i] = field;
                }
            }

            return result;
        }

        private static string NormalizeHeader(string? value)
            => (value ?? string.Empty)
                .Trim()
                .Replace(" ", string.Empty)
                .Replace("　", string.Empty)
                .Replace("（", "(")
                .Replace("）", ")")
                .ToUpperInvariant();

        private static string? NormalizeExcelDate(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var text = value.Trim();
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial)
                && serial >= 20000
                && serial <= 60000)
            {
                try
                {
                    return DateTime.FromOADate(serial).ToString("yyyyMMdd", CultureInfo.InvariantCulture);
                }
                catch
                {
                    return text;
                }
            }

            return text;
        }

        private static async Task<IReadOnlyList<IReadOnlyList<string>>> ReadTextAutoAsync(
            Stream stream,
            CancellationToken cancellationToken)
        {
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory, cancellationToken);
            var bytes = memory.ToArray();
            var text = DecodeText(bytes);
            var firstLine = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None).FirstOrDefault() ?? string.Empty;
            var delimiter = firstLine.Contains('\t') ? '\t' : ',';
            return ParseDelimited(text, delimiter);
        }

        private static async Task<IReadOnlyList<IReadOnlyList<string>>> ReadDelimitedAsync(
            Stream stream,
            char delimiter,
            CancellationToken cancellationToken)
        {
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory, cancellationToken);
            return ParseDelimited(DecodeText(memory.ToArray()), delimiter);
        }

        private static string DecodeText(byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            }

            try
            {
                var utf8 = new UTF8Encoding(false, true);
                return utf8.GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding(950).GetString(bytes);
            }
        }

        private static IReadOnlyList<IReadOnlyList<string>> ParseDelimited(string text, char delimiter)
        {
            var rows = new List<IReadOnlyList<string>>();
            var row = new List<string>();
            var cell = new StringBuilder();
            var quoted = false;

            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                if (quoted)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            cell.Append('"');
                            i++;
                        }
                        else
                        {
                            quoted = false;
                        }
                    }
                    else
                    {
                        cell.Append(ch);
                    }
                    continue;
                }

                if (ch == '"')
                {
                    quoted = true;
                }
                else if (ch == delimiter)
                {
                    row.Add(cell.ToString());
                    cell.Clear();
                }
                else if (ch == '\r' || ch == '\n')
                {
                    if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }
                    row.Add(cell.ToString());
                    cell.Clear();
                    rows.Add(row);
                    row = new List<string>();
                }
                else
                {
                    cell.Append(ch);
                }
            }

            if (cell.Length > 0 || row.Count > 0)
            {
                row.Add(cell.ToString());
                rows.Add(row);
            }

            return rows;
        }

        private static IReadOnlyList<IReadOnlyList<string>> ReadXlsx(Stream stream)
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            var sharedStrings = ReadSharedStrings(archive);
            var worksheetPath = ResolveFirstWorksheetPath(archive);
            var worksheetEntry = archive.GetEntry(worksheetPath)
                ?? throw new InvalidOperationException("Excel 檔案找不到第一個工作表。");

            using var worksheetStream = worksheetEntry.Open();
            var document = XDocument.Load(worksheetStream);
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var result = new List<IReadOnlyList<string>>();

            foreach (var rowElement in document.Descendants(ns + "row"))
            {
                var values = new SortedDictionary<int, string>();
                foreach (var cell in rowElement.Elements(ns + "c"))
                {
                    var reference = (string?)cell.Attribute("r") ?? string.Empty;
                    var columnIndex = GetColumnIndex(reference);
                    if (columnIndex < 0)
                    {
                        continue;
                    }

                    values[columnIndex] = ReadCellValue(cell, ns, sharedStrings);
                }

                var maxColumn = values.Count == 0 ? -1 : values.Keys.Max();
                var row = new List<string>(Math.Max(0, maxColumn + 1));
                for (var i = 0; i <= maxColumn; i++)
                {
                    row.Add(values.TryGetValue(i, out var value) ? value : string.Empty);
                }
                result.Add(row);
            }

            return result;
        }

        private static IReadOnlyList<string> ReadSharedStrings(ZipArchive archive)
        {
            var entry = archive.GetEntry("xl/sharedStrings.xml");
            if (entry == null)
            {
                return Array.Empty<string>();
            }

            using var stream = entry.Open();
            var document = XDocument.Load(stream);
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            return document.Descendants(ns + "si")
                .Select(x => string.Concat(x.Descendants(ns + "t").Select(t => t.Value)))
                .ToList();
        }

        private static string ResolveFirstWorksheetPath(ZipArchive archive)
        {
            var workbookEntry = archive.GetEntry("xl/workbook.xml")
                ?? throw new InvalidOperationException("Excel 檔案缺少 workbook.xml。");
            var relationshipEntry = archive.GetEntry("xl/_rels/workbook.xml.rels")
                ?? throw new InvalidOperationException("Excel 檔案缺少 workbook 關聯資料。");

            XNamespace mainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XNamespace relNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            XNamespace packageRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";

            using var workbookStream = workbookEntry.Open();
            var workbook = XDocument.Load(workbookStream);
            var firstSheet = workbook.Descendants(mainNs + "sheet").FirstOrDefault()
                ?? throw new InvalidOperationException("Excel 檔案沒有工作表。");
            var relationshipId = (string?)firstSheet.Attribute(relNs + "id")
                ?? throw new InvalidOperationException("Excel 工作表缺少關聯識別碼。");

            using var relationshipStream = relationshipEntry.Open();
            var relationships = XDocument.Load(relationshipStream);
            var target = relationships.Descendants(packageRelNs + "Relationship")
                .Where(x => string.Equals((string?)x.Attribute("Id"), relationshipId, StringComparison.Ordinal))
                .Select(x => (string?)x.Attribute("Target"))
                .FirstOrDefault();

            if (string.IsNullOrWhiteSpace(target))
            {
                throw new InvalidOperationException("Excel 檔案無法解析工作表路徑。");
            }

            var normalized = target.Replace('\\', '/').TrimStart('/');
            if (normalized.StartsWith("xl/", StringComparison.OrdinalIgnoreCase))
            {
                return normalized;
            }

            while (normalized.StartsWith("../", StringComparison.Ordinal))
            {
                normalized = normalized[3..];
            }

            return "xl/" + normalized;
        }

        private static string ReadCellValue(
            XElement cell,
            XNamespace ns,
            IReadOnlyList<string> sharedStrings)
        {
            var cellType = (string?)cell.Attribute("t");
            if (cellType == "inlineStr")
            {
                return string.Concat(cell.Descendants(ns + "t").Select(x => x.Value));
            }

            var value = cell.Element(ns + "v")?.Value ?? string.Empty;
            if (cellType == "s" && int.TryParse(value, out var index) && index >= 0 && index < sharedStrings.Count)
            {
                return sharedStrings[index];
            }

            if (cellType == "b")
            {
                return value == "1" ? "TRUE" : "FALSE";
            }

            return value;
        }

        private static int GetColumnIndex(string cellReference)
        {
            var index = 0;
            var found = false;
            foreach (var ch in cellReference)
            {
                if (!char.IsLetter(ch))
                {
                    break;
                }

                found = true;
                index = index * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
            }

            return found ? index - 1 : -1;
        }
    }
}
