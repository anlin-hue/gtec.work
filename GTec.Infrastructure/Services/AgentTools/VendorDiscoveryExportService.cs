using System.Text.Json;
using ClosedXML.Excel;
using GTec.Application.AgentTools;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.AgentTools;

public sealed class VendorDiscoveryExportService(ApplicationDbContext db) : IVendorDiscoveryExportService
{
    public async Task<VendorComparisonExportDto> GetAsync(int searchId, IReadOnlyCollection<int> candidateIds, bool canManageAll, string userId, CancellationToken cancellationToken = default)
    {
        var ids = candidateIds.Distinct().ToArray();
        if (ids.Length is < 1 or > 5) throw new InvalidOperationException("候選供應商必須選擇 1～5 家。");

        var search = await db.VendorDiscoverySearches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == searchId, cancellationToken)
            ?? throw new KeyNotFoundException("找不到供應商探索案件。");
        if (!canManageAll && search.CreatedById != userId) throw new UnauthorizedAccessException();
        if (!search.CurrentExecutionId.HasValue) throw new InvalidOperationException("案件尚無可匯出的執行結果。");

        var execution = await db.VendorDiscoveryExecutions.AsNoTracking()
            .SingleAsync(x => x.Id == search.CurrentExecutionId.Value, cancellationToken);
        var weights = JsonSerializer.Deserialize<VendorDiscoverySettings>(execution.SettingsSnapshotJson)
            ?? throw new InvalidOperationException("執行權重快照無法讀取。");
        var candidates = await db.VendorDiscoveryCandidates.AsNoTracking()
            .Where(x => x.SearchId == searchId && x.ExecutionId == execution.Id && ids.Contains(x.Id))
            .Include(x => x.Score)
            .Include(x => x.SpecificationMatches).ThenInclude(x => x.Specification)
            .Include(x => x.Evidence)
            .Include(x => x.RegistrySnapshots)
            .ToListAsync(cancellationToken);
        if (candidates.Count != ids.Length) throw new InvalidOperationException("選取的候選供應商不屬於目前執行結果。");

        var specifications = await db.VendorDiscoverySpecifications.AsNoTracking()
            .Where(x => x.SearchId == searchId && x.ExecutionId == execution.Id)
            .OrderBy(x => x.SortOrder).ToListAsync(cancellationToken);
        var projectDisplay = search.ProjectId.HasValue
            ? await db.Projects.AsNoTracking().Where(x => x.Id == search.ProjectId.Value).Select(x => x.ProjectNo + " " + x.ProjectNameCN).SingleOrDefaultAsync(cancellationToken)
            : "公司層級";

        return new VendorComparisonExportDto
        {
            SearchId = search.Id,
            SearchNo = search.SearchNo,
            RequirementName = search.RequirementName,
            ProjectDisplay = projectDisplay,
            ExecutionId = execution.Id,
            ExecutionSequence = execution.SequenceNo,
            WeightSnapshot = weights,
            GeneratedAt = DateTime.Now,
            Specifications = specifications.Select(x => new VendorComparisonSpecificationDto
            {
                Id = x.Id, SortOrder = x.SortOrder, Specification = x.Specification, Type = x.Type
            }).ToArray(),
            Candidates = ids.Select(id => candidates.Single(x => x.Id == id)).Select(x => new VendorComparisonCandidateDto
            {
                Id = x.Id,
                Name = x.FullName ?? x.ShortName ?? x.AgentOriginalName,
                ShortName = x.ShortName,
                TaxId = x.TaxId,
                Address = x.Address,
                Phone = x.Phone,
                Email = x.Email,
                Website = x.Website,
                SourceType = x.SourceType,
                RegistrationStatus = x.RegistrationStatus,
                MainProductsServices = x.MainProductsServices,
                QualificationStatus = x.QualificationStatus,
                AgentReason = x.AgentReason,
                DecisionStatus = DecisionText(x.DecisionStatus),
                DecisionNote = x.DecisionNote,
                SpecificationScore = x.Score?.SpecificationScore ?? 0,
                ExistingVendorScore = x.Score?.ExistingVendorScore ?? 0,
                SourceReliabilityScore = x.Score?.SourceReliabilityScore ?? 0,
                QualificationScore = x.Score?.QualificationScore ?? 0,
                ServiceAreaScore = x.Score?.ServiceAreaScore ?? 0,
                BrandAuthorizationScore = x.Score?.BrandAuthorizationScore ?? 0,
                TotalScore = x.Score?.TotalScore ?? 0,
                RegistrySnapshot = x.RegistrySnapshots.OrderByDescending(r => r.RetrievedAt).ThenByDescending(r => r.Id).Select(r => new VendorCandidateRegistrySnapshotDto
                {
                    SourceName = r.SourceName, SourceUrl = r.SourceUrl, BusinessNo = r.BusinessNo, RegisteredName = r.RegisteredName,
                    CompanyStatus = r.CompanyStatus, CompanyType = r.CompanyType, ResponsiblePerson = r.ResponsiblePerson, RegisteredAddress = r.RegisteredAddress,
                    CapitalAmount = r.CapitalAmount, PaidInCapitalAmount = r.PaidInCapitalAmount, EstablishmentDate = r.EstablishmentDate, LastApprovedDate = r.LastApprovedDate,
                    VerificationStatus = r.VerificationStatus, MatchScore = r.MatchScore, MatchReason = r.MatchReason, RetrievedAt = r.RetrievedAt
                }).FirstOrDefault(),
                SpecificationMatches = x.SpecificationMatches.OrderBy(m => m.Specification.SortOrder).Select(m => new VendorComparisonMatchDto
                {
                    SpecificationId = m.SpecificationId,
                    Specification = m.Specification.Specification,
                    Status = MatchText(m.Status),
                    Score = m.Score,
                    Reason = m.Reason,
                    Evidence = m.EvidenceSummary
                }).ToArray(),
                Evidence = x.Evidence.OrderByDescending(e => e.IsPrimary).Select(e => new VendorComparisonEvidenceDto
                {
                    Name = e.PageTitle ?? e.Url,
                    SourceType = e.SourceType,
                    Url = e.Url,
                    Summary = e.EvidenceSummary,
                    IsPrimary = e.IsPrimary,
                    VerifiedAt = e.VerifiedAt
                }).ToArray()
            }).ToArray()
        };
    }

    public byte[] BuildExcel(VendorComparisonExportDto model)
    {
        using var workbook = new XLWorkbook();
        BuildSummarySheet(workbook, model);
        BuildSpecificationSheet(workbook, model);
        BuildScoreSheet(workbook, model);
        BuildEvidenceSheet(workbook, model);
        BuildBasicInfoSheet(workbook, model);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void BuildSummarySheet(XLWorkbook workbook, VendorComparisonExportDto model)
    {
        var ws = workbook.Worksheets.Add("候選供應商比較");
        WriteWorkbookTitle(ws, model, "候選供應商比較");
        ws.Cell(4, 1).Value = "比較項目";
        for (var i = 0; i < model.Candidates.Count; i++) ws.Cell(4, i + 2).Value = model.Candidates[i].Name;
        var rows = new (string Label, Func<VendorComparisonCandidateDto, object?> Value)[]
        {
            ("公司名稱", x => x.Name), ("統編", x => x.TaxId), ("總分", x => x.TotalScore),
            ("規格符合度", x => x.SpecificationScore), ("既有供應商", x => x.ExistingVendorScore),
            ("來源可信度", x => x.SourceReliabilityScore), ("資格能力", x => x.QualificationScore),
            ("服務地區", x => x.ServiceAreaScore), ("品牌／授權", x => x.BrandAuthorizationScore),
            ("調查狀態", x => x.QualificationStatus), ("人工決策", x => x.DecisionStatus),
            ("電話", x => x.Phone), ("Email", x => x.Email), ("網站", x => x.Website)
        };
        for (var r = 0; r < rows.Length; r++)
        {
            ws.Cell(r + 5, 1).Value = rows[r].Label;
            for (var c = 0; c < model.Candidates.Count; c++) SetCellValue(ws.Cell(r + 5, c + 2), rows[r].Value(model.Candidates[c]));
        }
        FormatMatrix(ws, 4, 4 + rows.Length, 1 + model.Candidates.Count);
    }

    private static void BuildSpecificationSheet(XLWorkbook workbook, VendorComparisonExportDto model)
    {
        var ws = workbook.Worksheets.Add("規格比較表");
        WriteWorkbookTitle(ws, model, "規格比較表");
        var headers = new List<string> { "序號", "規格內容", "類型" };
        foreach (var candidate in model.Candidates) headers.AddRange(new[] { $"{candidate.Name}－狀態", $"{candidate.Name}－分數", $"{candidate.Name}－理由" });
        for (var c = 0; c < headers.Count; c++) ws.Cell(4, c + 1).Value = headers[c];
        for (var r = 0; r < model.Specifications.Count; r++)
        {
            var spec = model.Specifications[r];
            ws.Cell(r + 5, 1).Value = r + 1;
            ws.Cell(r + 5, 2).Value = spec.Specification;
            ws.Cell(r + 5, 3).Value = spec.Type;
            var col = 4;
            foreach (var candidate in model.Candidates)
            {
                var match = candidate.SpecificationMatches.FirstOrDefault(x => x.SpecificationId == spec.Id);
                ws.Cell(r + 5, col++).Value = match?.Status ?? "待確認";
                ws.Cell(r + 5, col).Value = match?.Score ?? 0;
                ws.Cell(r + 5, col++).Style.NumberFormat.Format = "0.00";
                ws.Cell(r + 5, col++).Value = match?.Reason ?? string.Empty;
            }
        }
        FormatTable(ws, 4, 4 + model.Specifications.Count, headers.Count);
        ws.Column(2).Width = 45;
    }

    private static void BuildScoreSheet(XLWorkbook workbook, VendorComparisonExportDto model)
    {
        var ws = workbook.Worksheets.Add("評分計算");
        WriteWorkbookTitle(ws, model, "評分計算");
        var row = 4;
        foreach (var candidate in model.Candidates)
        {
            ws.Cell(row, 1).Value = candidate.Name;
            ws.Range(row, 1, row, 4).Merge();
            StyleHeader(ws.Range(row, 1, row, 4));
            row++;
            foreach (var (label, score, weight) in ScoreDimensions(candidate, model.WeightSnapshot))
            {
                ws.Cell(row, 1).Value = label;
                ws.Cell(row, 2).Value = score;
                ws.Cell(row, 3).Value = weight / 100m;
                ws.Cell(row, 4).Value = score * weight / 100m;
                ws.Cell(row, 2).Style.NumberFormat.Format = "0.00";
                ws.Cell(row, 3).Style.NumberFormat.Format = "0.00%";
                ws.Cell(row, 4).Style.NumberFormat.Format = "0.00";
                row++;
            }
            ws.Cell(row, 1).Value = "TotalScore";
            ws.Cell(row, 4).Value = candidate.TotalScore;
            ws.Cell(row, 4).Style.NumberFormat.Format = "0.00";
            ws.Range(row, 1, row, 4).Style.Font.Bold = true;
            row += 2;
        }
        ws.Cell(3, 1).Value = "構面"; ws.Cell(3, 2).Value = "原始分數"; ws.Cell(3, 3).Value = "權重"; ws.Cell(3, 4).Value = "加權結果";
        StyleHeader(ws.Range(3, 1, 3, 4));
        FinishSheet(ws, row - 1, 4);
    }

    private static void BuildEvidenceSheet(XLWorkbook workbook, VendorComparisonExportDto model)
    {
        var ws = workbook.Worksheets.Add("來源與佐證");
        WriteWorkbookTitle(ws, model, "來源與佐證");
        var headers = new[] { "Candidate", "來源名稱", "Source Type", "URL", "摘要", "Primary Source", "查證時間" };
        for (var i = 0; i < headers.Length; i++) ws.Cell(4, i + 1).Value = headers[i];
        var row = 5;
        foreach (var candidate in model.Candidates)
        foreach (var evidence in candidate.Evidence)
        {
            ws.Cell(row, 1).Value = candidate.Name; ws.Cell(row, 2).Value = evidence.Name; ws.Cell(row, 3).Value = evidence.SourceType;
            ws.Cell(row, 4).Value = evidence.Url;
            if (Uri.TryCreate(evidence.Url, UriKind.Absolute, out var evidenceUri)) ws.Cell(row, 4).CreateHyperlink().ExternalAddress = evidenceUri;
            ws.Cell(row, 5).Value = evidence.Summary ?? string.Empty; ws.Cell(row, 6).Value = evidence.IsPrimary ? "是" : "否";
            ws.Cell(row, 7).Value = evidence.VerifiedAt.ToLocalTime(); ws.Cell(row, 7).Style.DateFormat.Format = "yyyy/MM/dd HH:mm";
            row++;
        }
        FormatTable(ws, 4, Math.Max(4, row - 1), headers.Length);
        ws.Column(4).Width = 45; ws.Column(5).Width = 55;
    }

    private static void BuildBasicInfoSheet(XLWorkbook workbook, VendorComparisonExportDto model)
    {
        var ws = workbook.Worksheets.Add("廠商基本資料");
        WriteWorkbookTitle(ws, model, "廠商基本資料");
        var headers = new[] { "公司名稱", "簡稱", "統編", "地址", "電話", "Email", "官網", "公司登記狀態", "主要產品／服務", "資格狀態", "服務能力", "品牌／授權資訊" };
        for (var i = 0; i < headers.Length; i++) ws.Cell(4, i + 1).Value = headers[i];
        for (var r = 0; r < model.Candidates.Count; r++)
        {
            var c = model.Candidates[r];
            var values = new object?[] { c.Name, c.ShortName, c.TaxId, c.Address, c.Phone, c.Email, c.Website, c.RegistrationStatus, c.MainProductsServices, c.QualificationStatus, c.AgentReason, null };
            for (var col = 0; col < values.Length; col++) SetCellValue(ws.Cell(r + 5, col + 1), values[col]);
            if (Uri.TryCreate(c.Website, UriKind.Absolute, out var websiteUri)) ws.Cell(r + 5, 7).CreateHyperlink().ExternalAddress = websiteUri;
        }
        FormatTable(ws, 4, 4 + model.Candidates.Count, headers.Length);
        ws.Column(4).Width = 35; ws.Column(7).Width = 35; ws.Column(9).Width = 45; ws.Column(11).Width = 45;
    }

    private static IEnumerable<(string Label, decimal Score, decimal Weight)> ScoreDimensions(
        VendorComparisonCandidateDto candidate,
        VendorDiscoverySettings weights)
    {
        yield return ("規格符合度", candidate.SpecificationScore, weights.SpecificationWeight);
        yield return ("既有供應商", candidate.ExistingVendorScore, weights.ExistingVendorWeight);
        yield return ("來源可信度", candidate.SourceReliabilityScore, weights.SourceReliabilityWeight);
        yield return ("資格能力", candidate.QualificationScore, weights.QualificationWeight);
        yield return ("服務地區", candidate.ServiceAreaScore, weights.ServiceAreaWeight);
        yield return ("品牌／授權", candidate.BrandAuthorizationScore, weights.BrandAuthorizationWeight);
    }

    private static void WriteWorkbookTitle(IXLWorksheet ws, VendorComparisonExportDto model, string title)
    {
        ws.Cell(1, 1).Value = title;
        ws.Cell(1, 1).Style.Font.Bold = true; ws.Cell(1, 1).Style.Font.FontSize = 16;
        ws.Cell(2, 1).Value = $"{model.SearchNo}｜{model.RequirementName}｜Execution #{model.ExecutionSequence}";
        ws.SheetView.FreezeRows(4);
        ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        ws.PageSetup.FitToPages(1, 0);
        ws.PageSetup.Header.Center.AddText(title);
        ws.PageSetup.Footer.Left.AddText($"AGV No：{model.SearchNo}｜Execution #{model.ExecutionSequence}");
        ws.PageSetup.Footer.Right.AddText("Page &P / &N");
    }

    private static void FormatMatrix(IXLWorksheet ws, int headerRow, int lastRow, int lastColumn)
    {
        StyleHeader(ws.Range(headerRow, 1, headerRow, lastColumn));
        ws.Range(headerRow, 1, lastRow, lastColumn).Style.Alignment.WrapText = true;
        ws.Columns(1, lastColumn).Width = 24;
        ws.Column(1).Width = 18;
        FinishSheet(ws, lastRow, lastColumn);
    }

    private static void FormatTable(IXLWorksheet ws, int headerRow, int lastRow, int lastColumn)
    {
        StyleHeader(ws.Range(headerRow, 1, headerRow, lastColumn));
        ws.Range(headerRow, 1, lastRow, lastColumn).Style.Alignment.WrapText = true;
        ws.Columns(1, lastColumn).Width = 18;
        FinishSheet(ws, lastRow, lastColumn);
    }

    private static void FinishSheet(IXLWorksheet ws, int lastRow, int lastColumn)
    {
        if (lastRow >= 4) ws.Range(4, 1, lastRow, lastColumn).SetAutoFilter();
        ws.Range(4, 1, Math.Max(4, lastRow), lastColumn).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        ws.Range(4, 1, Math.Max(4, lastRow), lastColumn).Style.Border.InsideBorder = XLBorderStyleValues.Hair;
    }

    private static void StyleHeader(IXLRange range)
    {
        range.Style.Font.Bold = true;
        range.Style.Fill.BackgroundColor = XLColor.FromHtml("#EAF2FF");
        range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        range.Style.Alignment.WrapText = true;
    }

    private static void SetCellValue(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null: cell.Value = string.Empty; break;
            case decimal number: cell.Value = number; cell.Style.NumberFormat.Format = "0.00"; break;
            case int number: cell.Value = number; break;
            case DateTime date: cell.Value = date; break;
            default: cell.Value = value.ToString() ?? string.Empty; break;
        }
    }

    private static string DecisionText(string value) => value switch { "Undecided" => "待確認", "Considering" => "列入考慮", "Rejected" => "不採用", _ => value };
    private static string MatchText(string value) => value switch { "Matched" => "符合", "Partial" => "部分符合", "Pending" => "待確認", "NotMatched" => "不符合", _ => value };
}
