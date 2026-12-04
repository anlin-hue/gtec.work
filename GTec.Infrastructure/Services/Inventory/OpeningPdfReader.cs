using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using GTec.Application.Inventory;

namespace GTec.Infrastructure.Services.Inventory;

internal sealed partial class OpeningPdfReader(IOpeningImageAiRecognizer ai)
{
    private const int MaxPages = 30;
    private const int MaxRows = 2000;

    public async Task<OpeningExcelImportService.ImportWorkbook> ReadAsync(Stream content, int batchId, int documentId,
        string? provider, CancellationToken ct)
    {
        var folder = Directory.CreateTempSubdirectory("gtec-opening-pdf-");
        try
        {
            var input = Path.Combine(folder.FullName, "source.pdf");
            await using (var output = File.Create(input)) await content.CopyToAsync(output, ct);
            var info = await RunAsync("pdfinfo", [input], ct);
            var pages = Pages().Match(info);
            if (!pages.Success || !int.TryParse(pages.Groups[1].Value, out var count) || count is < 1 or > MaxPages)
                throw new InvalidOperationException($"PDF 須為 1 至 {MaxPages} 頁。");

            var workbook = new OpeningExcelImportService.ImportWorkbook();
            for (var page = 1; page <= count; page++)
            {
                var number = page.ToString(CultureInfo.InvariantCulture);
                var text = await RunAsync("pdftotext", ["-f", number, "-l", number, "-enc", "UTF-8", "-layout", input, "-"], ct);
                var rows = text.Split('\n').Select((line, index) => (Text: line.Trim(), Number: index + 1))
                    .Where(line => line.Text.Length > 0)
                    .Select(line => MakeRow(line.Number, Columns().Split(line.Text))).ToList();
                if (rows.Count == 0)
                    rows = await ReadScannedPageAsync(input, folder.FullName, number, batchId, documentId, provider, ct);

                if (rows.Count > MaxRows + 1 || rows.Any(x => x.Cells.Count > 100 || x.Cells.Any(c => c.Text.Length > 10000)))
                    throw new InvalidOperationException($"第 {page} 頁資料過大，請拆分 PDF。");
                var columnCount = rows.Max(x => x.Cells.Count);
                foreach (var row in rows)
                    while (row.Cells.Count < columnCount) row.Cells.Add(new());
                workbook.Sheets.Add(new() { Name = $"PDF {number}", PageNumber = page, ColumnCount = columnCount, Rows = rows });
            }
            return workbook;
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private async Task<List<OpeningExcelImportService.ImportSourceRow>> ReadScannedPageAsync(string input, string folder,
        string page, int batchId, int documentId, string? provider, CancellationToken ct)
    {
        var configured = await ai.ProvidersAsync(ct);
        var selected = string.IsNullOrWhiteSpace(provider) && configured.Count == 1 ? configured[0].Code : provider;
        if (!configured.Any(x => x.Code == selected))
            throw new InvalidOperationException($"第 {page} 頁沒有文字層，請選擇已啟用的圖片辨識服務後重新解析。");
        var image = Path.Combine(folder, $"page-{page}");
        await RunAsync("pdftoppm", ["-f", page, "-l", page, "-singlefile", "-scale-to", "1800", "-jpeg", input, image], ct);
        var bytes = await File.ReadAllBytesAsync(image + ".jpg", ct);
        var recognized = await ai.RecognizeAsync(selected!, batchId, documentId, bytes, "image/jpeg", ct);
        var header = new[] { "SKU", "Name", "Specification", "Warehouse", "Location", "Quantity", "Unit", "Cost", "Lot", "Serial", "Remark" };
        var rows = new List<OpeningExcelImportService.ImportSourceRow> { MakeRow(1, header) };
        foreach (var candidate in recognized.Rows)
        {
            var row = MakeRow(rows.Count + 1, [candidate.Sku,candidate.ItemName,candidate.Specification,candidate.Warehouse,
                candidate.Location,candidate.Quantity,candidate.Unit,candidate.Cost,candidate.Lot,candidate.Serial,candidate.Remark]);
            row.RecognitionNote = candidate.RecognitionNote;
            row.RequiresReview = candidate.RequiresReview || candidate.Confidence is null or < 0.8m;
            rows.Add(row);
        }
        if (rows.Count == 1)
        {
            var unreadable = MakeRow(2, ["未辨識到可用明細，請核對原始掃描頁。"]);
            unreadable.RequiresReview = true;
            rows.Add(unreadable);
        }
        return rows;
    }

    private static OpeningExcelImportService.ImportSourceRow MakeRow(int number, IEnumerable<string> fields) =>
        new() { Number = number, Cells = fields.Select(x => new OpeningExcelImportService.ImportCell { Text = x }).ToList() };

    private static async Task<string> RunAsync(string executable, string[] args, CancellationToken ct)
    {
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8
        };
        start.Environment["LC_ALL"] = "C";
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        Process process;
        try { process = Process.Start(start) ?? throw new InvalidOperationException("PDF 工具未能啟動。"); }
        catch (Win32Exception ex) { throw new InvalidOperationException($"缺少 PDF 工具 {executable}，請確認 Poppler 環境。", ex); }
        using (process)
        {
            try
            {
                var output = ReadOutputAsync(process.StandardOutput, timeout.Token);
                var error = process.StandardError.BaseStream.CopyToAsync(Stream.Null, timeout.Token);
                // Observe stdout first so malformed input cannot block after the bounded reader stops.
                var result = await output;
                await Task.WhenAll(error, process.WaitForExitAsync(timeout.Token));
                if (process.ExitCode != 0) throw new InvalidOperationException("PDF 無法解析。請確認檔案未加密或損壞。");
                return result;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new InvalidOperationException("PDF 解析工具逾時，請拆分後重試。");
            }
            finally
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync(CancellationToken.None);
                }
            }
        }
    }

    private static async Task<string> ReadOutputAsync(StreamReader reader, CancellationToken ct)
    {
        var output = new System.Text.StringBuilder();
        var buffer = new char[4096];
        int length;
        while ((length = await reader.ReadAsync(buffer, ct)) > 0)
        {
            if (output.Length + length > 2 * 1024 * 1024) throw new InvalidOperationException("PDF 頁面文字過大。");
            output.Append(buffer, 0, length);
        }
        return output.ToString();
    }

    [GeneratedRegex(@"^Pages:\s+([0-9]+)\s*$", RegexOptions.Multiline)]
    private static partial Regex Pages();

    [GeneratedRegex(@"\s{2,}|\t")]
    private static partial Regex Columns();
}
