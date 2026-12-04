using GTec.Application.Common.Authorization;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectReportService : IProjectReportService
    {
        private readonly ApplicationDbContext _db;
        private readonly IProjectService _projectService;
        private readonly IProjectContractService _projectContractService;
        private readonly IProjectFinanceService _projectFinanceService;
        private readonly IProjectBudgetService _projectBudgetService;
        private readonly IProjectAmountSummaryService _amountSummaryService;
        private readonly IProjectDocumentService _projectDocumentService;
        private readonly IProjectPhotoService _projectPhotoService;

        public ProjectReportService(
            ApplicationDbContext db,
            IProjectService projectService,
            IProjectContractService projectContractService,
            IProjectFinanceService projectFinanceService,
            IProjectBudgetService projectBudgetService,
            IProjectAmountSummaryService amountSummaryService,
            IProjectDocumentService projectDocumentService,
            IProjectPhotoService projectPhotoService)
        {
            _db = db;
            _projectService = projectService;
            _projectContractService = projectContractService;
            _projectFinanceService = projectFinanceService;
            _projectBudgetService = projectBudgetService;
            _amountSummaryService = amountSummaryService;
            _projectDocumentService = projectDocumentService;
            _projectPhotoService = projectPhotoService;
        }

        public async Task<ProjectReportIndexDto> GetIndexAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var project = await _projectService.GetByIdAsync(projectId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案資料。");

            return new ProjectReportIndexDto
            {
                Project = project,
                ProjectId = project.Id,
                ProjectNo = project.ProjectNo,
                ProjectNameCN = project.ProjectNameCN
            };
        }

        public async Task<ProjectReportFileDto> ExportProjectsAsync(CancellationToken cancellationToken = default)
        {
            var projects = await _projectService.GetActiveListAsync(cancellationToken);
            var rows = new List<IReadOnlyList<object?>>
            {
                new object?[] { "專案編號", "專案名稱", "年度", "業主", "訂購者", "專案經理", "開始日期", "完工日期", "收入端合約金額", "目前預算金額", "預算毛利率", "進度", "狀態" }
            };

            var amountSummaries = await _amountSummaryService.GetSummariesAsync(projects.Select(x => x.Id), cancellationToken);

            rows.AddRange(projects
                .OrderBy(x => x.ProjectNo)
                .Select(x =>
                {
                    var hasAmountSummary = amountSummaries.TryGetValue(x.Id, out var amountSummary);
                    var contractAmount = hasAmountSummary ? amountSummary!.RevenueContractAmount : 0m;
                    var budgetAmount = hasAmountSummary ? amountSummary!.BudgetAmount : 0m;
                    var budgetGrossMarginRate = hasAmountSummary ? amountSummary!.BudgetGrossMarginRate : null;

                    return new object?[]
                    {
                        x.ProjectNo,
                        x.ProjectNameCN,
                        x.Year,
                        x.OwnerName,
                        x.OrdererName,
                        x.ProjectManagerName,
                        DateText(x.StartDate),
                        DateText(x.EndDate),
                        contractAmount,
                        budgetAmount,
                        budgetGrossMarginRate,
                        x.ProgressPercent ?? 0m,
                        x.ProjectStatusName
                    };
                }));

            return BuildFile("Projects", "專案清單", rows);
        }

        public Task<ProjectReportFileDto> ExportContractsAsync(int projectId, CancellationToken cancellationToken = default)
        {
            return ExportContractsAsync(
                projectId,
                new ProjectDataAccessContext { HasGlobalAccess = true },
                cancellationToken);
        }

        public async Task<ProjectReportFileDto> ExportContractsAsync(
            int projectId,
            ProjectDataAccessContext access,
            CancellationToken cancellationToken = default)
        {
            var project = await GetProjectOrThrowAsync(projectId, cancellationToken);
            var contracts = await _projectContractService.GetListByProjectIdAsync(projectId, access, cancellationToken);
            var rows = new List<IReadOnlyList<object?>>
            {
                new object?[] { "合約類型", "合約編號", "合約名稱", "業主 / 客戶", "合約對象", "幣別", "原始金額", "稅額", "合約總額", "變更金額", "最終合約金額", "已請款 / 已估驗", "比例", "簽約日期", "合約起日", "合約迄日", "狀態", "附件數" }
            };

            rows.AddRange(contracts
                .OrderBy(x => x.ContractTypeCode)
                .ThenBy(x => x.ContractNo)
                .Select(x => new object?[]
                {
                    x.ContractTypeName,
                    x.ContractNo,
                    x.ContractName,
                    x.OwnerVendorName,
                    x.ContractVendorName ?? x.VendorName,
                    x.CurrencyCode,
                    x.ContractAmount ?? 0m,
                    x.TaxAmount ?? 0m,
                    x.TotalAmount ?? 0m,
                    x.ChangeAmount ?? 0m,
                    x.FinalContractAmount ?? 0m,
                    x.BilledAmount ?? 0m,
                    x.BillingPercent ?? 0m,
                    DateText(x.SignedDate),
                    DateText(x.ContractStartDate),
                    DateText(x.ContractEndDate),
                    x.ContractStatusName,
                    x.ContractFileCount
                }));

            return BuildProjectFile(project, "Contracts", "專案合約清單", rows);
        }

        public async Task<ProjectReportFileDto> ExportFinanceAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var finance = await _projectFinanceService.GetProjectFinanceDetailAsync(projectId, cancellationToken);
            var rows = new List<IReadOnlyList<object?>>
            {
                new object?[] { "項目", "數值" },
                new object?[] { "專案編號", finance.ProjectNo },
                new object?[] { "專案名稱", finance.ProjectNameCN },
                new object?[] { "收入端合約總額", finance.OwnerContractAmount },
                new object?[] { "下包合約總額", finance.SubcontractAmount },
                new object?[] { "收入端有效請款", finance.OwnerBilledAmount },
                new object?[] { "有效下包估驗", finance.SubcontractValuationAmount },
                new object?[] { "預估毛利", finance.EstimatedGrossProfit },
                new object?[] { "預估毛利率", finance.EstimatedGrossMarginRate },
                new object?[] { "目前有效預算版本", finance.HasCurrentBudget ? $"{finance.CurrentBudgetNo} {finance.CurrentBudgetName} v{finance.CurrentBudgetVersion}" : "尚未設定正式目前版本" },
                new object?[] { "目前預算總成本", finance.BudgetTotalCost },
                new object?[] { "預算已投入成本", finance.BudgetAccumulatedCost },
                new object?[] { "預算毛利", finance.BudgetGrossProfit },
                new object?[] { "預算毛利率", finance.BudgetGrossMarginRate },
                new object?[] { "實際成本", finance.ActualCostAmount },
                new object?[] { "成本執行率", finance.BudgetCostExecutionRate },
                new object?[] { "預算差異", finance.BudgetCostVarianceAmount },
                new object?[] { "文件完成率", finance.DocumentReadyRate }
            };

            rows.Add(new object?[] { string.Empty, string.Empty });
            rows.Add(new object?[] { "預算分類", "預算成本", "已投入成本", "尚須完成", "變異", "完成率", "項目數" });
            rows.AddRange(finance.BudgetCategorySummaries.Select(x => new object?[]
            {
                $"{x.ParentCategoryName} / {x.CategoryName}",
                x.TotalCost,
                x.AccumulatedCost,
                x.RemainingAmount,
                x.VarianceAmount,
                x.CompletionRate,
                x.ItemCount
            }));

            return BuildProjectFile(finance.Project, "Finance", "專案財務摘要", rows);
        }

        public async Task<ProjectReportFileDto> ExportBudgetAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var project = await GetProjectOrThrowAsync(projectId, cancellationToken);
            var budget = await _projectBudgetService.GetCurrentDetailByProjectIdAsync(projectId, cancellationToken);
            var rows = new List<IReadOnlyList<object?>>
            {
                new object?[] { "大分類", "細分類", "項目編號", "項目名稱", "廠商名稱", "廠牌", "單位", "數量", "單價", "完成本案全部成本", "累積至今完成成本", "預計尚須完成金額", "變異", "完成率", "核准狀態", "排序", "說明", "備註" }
            };

            if (budget == null)
            {
                rows.Add(new object?[] { "尚未設定正式目前預算版本", string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty });
            }
            else
            {
                rows.AddRange(budget.Items
                    .OrderBy(x => x.ParentCategoryCode)
                    .ThenBy(x => x.CategoryCode)
                    .ThenBy(x => x.SortOrder)
                    .Select(x => new object?[]
                    {
                        x.ParentCategoryName,
                        x.CategoryName,
                        x.ItemCode,
                        x.ItemName,
                        x.VendorName,
                        x.BrandName,
                        x.Unit,
                        x.Quantity ?? 0m,
                        x.UnitPrice ?? 0m,
                        x.TotalCost,
                        x.AccumulatedCost,
                        x.RemainingAmount,
                        x.VarianceAmount,
                        x.CompletionRate,
                        x.ApprovalStatusName,
                        x.SortOrder,
                        x.Description,
                        x.Remark
                    }));
            }

            return BuildProjectFile(project, "Budget", "專案預算明細", rows);
        }

        public async Task<ProjectReportFileDto> ExportDocumentsAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var project = await GetProjectOrThrowAsync(projectId, cancellationToken);
            var documents = await _projectDocumentService.GetListByProjectIdAsync(projectId, cancellationToken);
            var isoRecords = await _db.IsoRecordDocuments.AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.IsActive && x.DeletedAt == null)
                .OrderByDescending(x => x.RecordDate)
                .ThenBy(x => x.RecordNo)
                .ToListAsync(cancellationToken);

            var rows = new List<IReadOnlyList<object?>>
            {
                new object?[] { "類型", "分類 / 表單", "文件名稱", "版本", "檔名 / 紀錄編號", "檔案大小", "日期", "建立時間", "下載次數", "狀態 / 說明" }
            };

            rows.AddRange(documents.Select(x => new object?[]
            {
                "專案文件",
                x.DocumentCategoryName,
                x.DisplayName,
                x.VersionNo,
                x.OriginalFileName,
                x.SizeText,
                string.Empty,
                DateTimeText(x.CreatedAt),
                x.DownloadCount,
                x.Description
            }));

            rows.AddRange(isoRecords.Select(x => new object?[]
            {
                "ISO 紀錄文件",
                $"{x.FormCode} {x.FormName}",
                x.RecordTitle,
                x.CurrentVersionNo,
                x.RecordNo,
                string.Empty,
                DateText(x.RecordDate),
                DateTimeText(x.CreatedAt),
                string.Empty,
                x.Status
            }));

            return BuildProjectFile(project, "Documents", "專案文件清冊", rows);
        }

        public async Task<ProjectReportFileDto> ExportPhotosAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var project = await GetProjectOrThrowAsync(projectId, cancellationToken);
            var photos = await _projectPhotoService.GetListByProjectIdAsync(projectId, cancellationToken);
            var rows = new List<IReadOnlyList<object?>>
            {
                new object?[] { "照片類別", "照片群組", "照片標題", "拍攝時間", "拍攝地點", "緯度", "經度", "寬度", "高度", "相機品牌", "相機型號", "是否封面", "是否公開", "排序", "原始檔名", "檔案大小", "建立時間" }
            };

            rows.AddRange(photos.Select(x => new object?[]
            {
                x.PhotoCategoryName,
                x.GroupName,
                x.Title,
                DateTimeText(x.TakenAt),
                x.LocationName,
                x.Latitude,
                x.Longitude,
                x.ImageWidth,
                x.ImageHeight,
                x.CameraMake,
                x.CameraModel,
                x.IsCover ? "是" : "否",
                x.IsPublic ? "是" : "否",
                x.SortOrder,
                x.OriginalFileName,
                x.SizeText,
                DateTimeText(x.CreatedAt)
            }));

            return BuildProjectFile(project, "Photos", "專案照片清冊", rows);
        }

        private async Task<ProjectDto> GetProjectOrThrowAsync(int projectId, CancellationToken cancellationToken)
        {
            return await _projectService.GetByIdAsync(projectId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案資料。");
        }

        private static ProjectReportFileDto BuildProjectFile(ProjectDto project, string code, string title, IReadOnlyList<IReadOnlyList<object?>> rows)
        {
            var projectNo = SanitizeFileName(project.ProjectNo);
            return BuildFile($"{projectNo}_{code}", title, rows);
        }

        private static ProjectReportFileDto BuildFile(string fileCode, string sheetName, IReadOnlyList<IReadOnlyList<object?>> rows)
        {
            var stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
            var fileName = $"{SanitizeFileName(fileCode)}_{stamp}.xlsx";

            return new ProjectReportFileDto
            {
                FileName = fileName,
                Content = SimpleXlsxBuilder.BuildSingleSheet(sheetName, rows)
            };
        }

        private static string SanitizeFileName(string? value)
        {
            var text = string.IsNullOrWhiteSpace(value) ? "ProjectReport" : value.Trim();
            foreach (var invalid in Path.GetInvalidFileNameChars())
            {
                text = text.Replace(invalid, '_');
            }

            return text;
        }

        private static string DateText(DateTime? value) => value.HasValue ? value.Value.ToString("yyyy/MM/dd") : string.Empty;
        private static string DateTimeText(DateTime? value) => value.HasValue ? value.Value.ToString("yyyy/MM/dd HH:mm") : string.Empty;
    }
}
