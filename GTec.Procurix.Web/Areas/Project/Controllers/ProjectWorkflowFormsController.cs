using System.Security.Claims;
using System.Text.Json;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Domain.Entities;
using GTec.Domain.Authorization;
using GTec.Procurix.Web.Authorization;
using GTec.Procurix.Web.Areas.Project.Models;
using GTec.Procurix.Web.Infrastructure;
using GTec.Procurix.Web.Infrastructure.Mvc;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GTec.Procurix.Web.Areas.Project.Controllers
{
    [Area("Project")]
    [Authorize]
    [Route("Project/[controller]/[action]")]
    public class ProjectWorkflowFormsController : Controller
    {
        private const string WorkflowFormAttachmentType = "PROJECT_WORKFLOW_FORM";
        private const string ApprovalDocumentCategory = "APPROVAL_DOCUMENT";
        private readonly IProjectWorkflowFormService _formService;
        private readonly IProjectService _projectService;
        private readonly IProjectBusinessAttachmentService _attachmentService;
        private readonly PdfPreviewStore _pdfPreviewStore;
        private readonly IWebHostEnvironment _webHostEnvironment;
        private readonly ApplicationDbContext _db;
        private readonly IProjectPagePermissionService _projectPagePermissionService;

        public ProjectWorkflowFormsController(
            IProjectWorkflowFormService formService,
            IProjectService projectService,
            IProjectBusinessAttachmentService attachmentService,
            PdfPreviewStore pdfPreviewStore,
            IWebHostEnvironment webHostEnvironment,
            ApplicationDbContext db,
            IProjectPagePermissionService projectPagePermissionService)
        {
            _formService = formService;
            _projectService = projectService;
            _attachmentService = attachmentService;
            _pdfPreviewStore = pdfPreviewStore;
            _webHostEnvironment = webHostEnvironment;
            _db = db;
            _projectPagePermissionService = projectPagePermissionService;
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Index(int projectId, CancellationToken cancellationToken)
        {
            var model = await _formService.GetIndexAsync(projectId, cancellationToken);
            ViewData["ActiveTab"] = "PROJECT_WORKFLOW_FORMS";
            ViewBag.ProjectDetail = model.Project;
            return View(model);
        }

        [Authorize(Policy = "Project.Projects.View")]
        [HttpGet]
        public async Task<IActionResult> Management(string formTypeCode, string? key, CancellationToken cancellationToken)
        {
            var model = await _formService.GetManagementIndexAsync(formTypeCode, cancellationToken);
            var allowed = new List<ProjectWorkflowFormManagementItemDto>();
            foreach (var row in model.Items)
            {
                var permission = await _projectPagePermissionService.GetAsync(User, row.ProjectId, cancellationToken);
                if (permission.CanViewProjectDetails) allowed.Add(row);
            }
            model.Items = allowed;
            ViewData["Title"] = model.PageTitle;
            ViewData["SidebarKey"] = key;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> QuotationAuthorizations(int projectId, CancellationToken cancellationToken)
        {
            var model = await _formService.GetIndexAsync(projectId, cancellationToken);
            ViewData["ActiveTab"] = "PROJECT_WORKFLOW_FORMS";
            ViewBag.ProjectDetail = model.Project;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> BidCostAnalyses(int projectId, CancellationToken cancellationToken)
        {
            // 476: 版本清單顯示前，先把既有 BOQ 採用金額回算到各成本分類與版本預估成本。
            // 這也會補回 464~475 期間已經存下來、但尚未同步到 BCA 的既有價格。
            await RefreshBidCostAnalysisFromBoqPricingAsync(projectId, null, cancellationToken);

            var model = await _formService.GetIndexAsync(projectId, cancellationToken);
            ViewData["ActiveTab"] = "PROJECT_WORKFLOW_FORMS";
            ViewBag.ProjectDetail = model.Project;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> BidBoqDetails(
            int projectId,
            int? formId,
            string? keyword,
            string? itemKind,
            string? unit,
            string? sourceFile,
            bool? hasQuantity,
            int? costItemIndex,
            string? costCategory,
            string? viewMode,
            string? groupRefItemCode,
            string? groupItemName,
            string? groupUnit,
            string? groupSpecification,
            int pageIndex = 1,
            int pageSize = 10,
            CancellationToken cancellationToken = default)
        {
            var project = await _projectService.GetByIdAsync(projectId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的備標專案。");

            pageIndex = Math.Max(1, pageIndex);
            var allowedPageSizes = new[] { 10, 20, 50, 100 };
            pageSize = allowedPageSizes.Contains(pageSize) ? pageSize : 10;
            keyword = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();
            itemKind = string.IsNullOrWhiteSpace(itemKind) ? null : itemKind.Trim();
            unit = string.IsNullOrWhiteSpace(unit) ? null : unit.Trim();
            sourceFile = string.IsNullOrWhiteSpace(sourceFile) ? null : sourceFile.Trim();
            costCategory = string.IsNullOrWhiteSpace(costCategory) ? null : costCategory.Trim();
            viewMode = string.Equals(viewMode, "summary", StringComparison.OrdinalIgnoreCase) ? "summary" : "detail";
            groupRefItemCode = string.IsNullOrWhiteSpace(groupRefItemCode) ? null : groupRefItemCode.Trim();
            groupItemName = string.IsNullOrWhiteSpace(groupItemName) ? null : groupItemName.Trim();
            groupUnit = string.IsNullOrWhiteSpace(groupUnit) ? null : groupUnit.Trim();
            groupSpecification = string.IsNullOrWhiteSpace(groupSpecification) ? null : groupSpecification.Trim();

            var baseQuery = _db.ProjectBidBoqItems
                .AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.IsActive);
            if (formId.HasValue)
                baseQuery = baseQuery.Where(x => x.ProjectWorkflowFormId == formId.Value || x.ProjectWorkflowFormId == null);

            // 465: 從成本分析分類進入標單明細時，以既有 BOQ Mapping 做伺服器端篩選。
            // 不靠 Category 字串猜測，避免同名分類或人工改名造成明細錯置。
            if (formId.HasValue && costItemIndex.HasValue && costItemIndex.Value >= 0)
            {
                var mappedBoqIds = _db.ProjectBidCostItemBoqItems.AsNoTracking()
                    .Where(x => x.ProjectId == projectId
                                && x.ProjectWorkflowFormId == formId.Value
                                && x.CostItemIndex == costItemIndex.Value)
                    .Select(x => x.BoqItemId);
                baseQuery = baseQuery.Where(x => mappedBoqIds.Contains(x.Id));
            }

            // 467: 彙總列可回到同類來源明細；條件用原始 RefItemCode + Unit + ItemName，避免只用名稱誤併規格。
            if (!string.IsNullOrWhiteSpace(groupRefItemCode))
                baseQuery = baseQuery.Where(x => x.RefItemCode == groupRefItemCode);
            if (!string.IsNullOrWhiteSpace(groupItemName))
                baseQuery = baseQuery.Where(x => x.ItemName == groupItemName);
            if (!string.IsNullOrWhiteSpace(groupUnit))
                baseQuery = baseQuery.Where(x => x.Unit == groupUnit);
            if (!string.IsNullOrWhiteSpace(groupSpecification))
                baseQuery = baseQuery.Where(x => x.Specification == groupSpecification);

            var hasDocumentExtractedSource = await baseQuery
                .AnyAsync(x => x.ItemKind == "DOCUMENT_EXTRACTED", cancellationToken);

            var itemKindOptions = await baseQuery
                .Where(x => x.ItemKind != null && x.ItemKind != "")
                .Select(x => x.ItemKind!)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(cancellationToken);
            var unitOptions = await baseQuery
                .Where(x => x.Unit != null && x.Unit != "")
                .Select(x => x.Unit!)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(cancellationToken);
            var sourceFileOptions = await baseQuery
                .Where(x => x.SourceFile != null && x.SourceFile != "")
                .Select(x => x.SourceFile!)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(cancellationToken);

            // 471: UI 顯示一律優先採用 com.Unit 的 DisplaySymbol / UnitName，原始 BOQ UnitCode 保留不改寫。
            var unitDisplayRows = await _db.Units.AsNoTracking()
                .Where(x => x.IsActive)
                .Select(x => new { x.UnitCode, x.UnitName, x.DisplaySymbol })
                .ToListAsync(cancellationToken);
            var unitDisplayNames = unitDisplayRows
                .Where(x => !string.IsNullOrWhiteSpace(x.UnitCode))
                .GroupBy(x => x.UnitCode.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => !string.IsNullOrWhiteSpace(g.First().DisplaySymbol) ? g.First().DisplaySymbol! : g.First().UnitName,
                    StringComparer.OrdinalIgnoreCase);

            var query = baseQuery;

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    (x.ItemNo != null && x.ItemNo.Contains(keyword)) ||
                    (x.RefItemCode != null && x.RefItemCode.Contains(keyword)) ||
                    x.ItemName.Contains(keyword));
            }
            if (!string.IsNullOrWhiteSpace(itemKind))
                query = query.Where(x => x.ItemKind == itemKind);
            if (!string.IsNullOrWhiteSpace(unit))
                query = query.Where(x => x.Unit == unit);
            if (!string.IsNullOrWhiteSpace(sourceFile))
                query = query.Where(x => x.SourceFile == sourceFile);
            if (hasQuantity.HasValue)
                query = hasQuantity.Value ? query.Where(x => x.Quantity.HasValue) : query.Where(x => !x.Quantity.HasValue);

            IReadOnlyList<ProjectBidBoqItem> items = Array.Empty<ProjectBidBoqItem>();
            IReadOnlyList<ProjectBidBoqSummaryItem> summaryItems = Array.Empty<ProjectBidBoqSummaryItem>();
            IReadOnlyDictionary<long, IReadOnlyList<long>> sameItemGroupIds = new Dictionary<long, IReadOnlyList<long>>();
            IReadOnlyDictionary<long, decimal> sameItemGroupTotalQuantities = new Dictionary<long, decimal>();
            int totalCount;

            if (viewMode == "summary")
            {
                // 同類工項彙總僅做估價層整理，不改寫原始 BOQ，也不需要重新跑 Agent 主分析。
                // 491：自動合併至少要求 RefItemCode + Unit + ItemName + Specification + PricingType 一致。
                // 非 ITEMIZED 工項（總價／百分比／暫列款等）不可互相合併，避免把不同計價基礎錯當成同一單價工項。
                var allRows = await query
                    .OrderBy(x => x.SortOrder)
                    .ThenBy(x => x.Id)
                    .ToListAsync(cancellationToken);

                var groups = allRows
                    .GroupBy(x => new
                    {
                        RefItemCode = (x.RefItemCode ?? string.Empty).Trim().ToUpperInvariant(),
                        Unit = (x.Unit ?? string.Empty).Trim().ToUpperInvariant(),
                        ItemName = (x.ItemName ?? string.Empty).Trim(),
                        Specification = (x.Specification ?? string.Empty).Trim(),
                        PricingType = (x.PricingType ?? string.Empty).Trim().ToUpperInvariant(),
                        NonItemizedKey = string.Equals((x.PricingType ?? string.Empty).Trim(), "ITEMIZED", StringComparison.OrdinalIgnoreCase)
                            ? string.Empty
                            : (x.SourceItemKey ?? x.Id.ToString()).Trim().ToUpperInvariant()
                    })
                    .Select(g =>
                    {
                        var rows = g.OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToList();
                        var prices = rows.Where(x => x.AdoptedUnitPrice.HasValue).Select(x => x.AdoptedUnitPrice!.Value).Distinct().ToList();
                        var sourceNames = rows.Where(x => !string.IsNullOrWhiteSpace(x.PriceSourceName)).Select(x => x.PriceSourceName!).Distinct().ToList();
                        return new ProjectBidBoqSummaryItem
                        {
                            GroupKey = $"{g.Key.RefItemCode}|{g.Key.Unit}|{g.Key.ItemName}|{g.Key.Specification}|{g.Key.PricingType}",
                            RefItemCode = string.IsNullOrWhiteSpace(rows[0].RefItemCode) ? null : rows[0].RefItemCode,
                            ItemName = rows[0].ItemName,
                            Unit = rows[0].Unit,
                            ItemKind = rows.Select(x => x.ItemKind).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)),
                            PricingType = rows.Select(x => x.PricingType).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)),
                            Specification = rows.Select(x => x.Specification).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)),
                            SourceReference = rows.Select(x => x.SourceReference).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)),
                            TotalQuantity = rows.Any(x => x.Quantity.HasValue) ? rows.Where(x => x.Quantity.HasValue).Sum(x => x.Quantity ?? 0m) : null,
                            ItemCount = rows.Count,
                            AdoptedUnitPrice = prices.Count == 1 ? prices[0] : null,
                            AdoptedAmount = rows.Any(x => x.AdoptedAmount.HasValue) ? rows.Sum(x => x.AdoptedAmount ?? 0m) : null,
                            PriceSourceName = sourceNames.Count == 1 ? sourceNames[0] : (sourceNames.Count > 1 ? "多種來源" : null),
                            PrimaryBoqItemId = rows[0].Id,
                            BoqItemIds = rows.Select(x => x.Id).ToList()
                        };
                    })
                    .OrderBy(x => x.RefItemCode ?? string.Empty)
                    .ThenBy(x => x.ItemName)
                    .ToList();

                totalCount = groups.Count;
                var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
                if (pageIndex > totalPages) pageIndex = totalPages;
                summaryItems = groups.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToList();
            }
            else
            {
                // 473: 明細模式採用 Agent 單價時，也要知道相同工項的完整群組，
                // 讓 PM 可選擇只套用本筆或同步套用同 RefItemCode + Unit + ItemName 的全部 BOQ。
                // 群組範圍以目前成本分類 / 來源明細篩選後的 baseQuery 為準，不受頁碼與關鍵字影響。
                var sameItemRows = await baseQuery
                    .Select(x => new { x.Id, x.RefItemCode, x.Unit, x.ItemName, x.Quantity, x.Specification, x.PricingType, x.SourceItemKey })
                    .ToListAsync(cancellationToken);
                var sameItemGroups = sameItemRows
                    .GroupBy(x => new
                    {
                        RefItemCode = (x.RefItemCode ?? string.Empty).Trim().ToUpperInvariant(),
                        Unit = (x.Unit ?? string.Empty).Trim().ToUpperInvariant(),
                        ItemName = (x.ItemName ?? string.Empty).Trim(),
                        Specification = (x.Specification ?? string.Empty).Trim(),
                        PricingType = (x.PricingType ?? string.Empty).Trim().ToUpperInvariant(),
                        NonItemizedKey = string.Equals((x.PricingType ?? string.Empty).Trim(), "ITEMIZED", StringComparison.OrdinalIgnoreCase)
                            ? string.Empty
                            : (x.SourceItemKey ?? x.Id.ToString()).Trim().ToUpperInvariant()
                    })
                    .ToList();
                sameItemGroupIds = sameItemGroups
                    .SelectMany(g =>
                    {
                        IReadOnlyList<long> ids = g.Select(x => x.Id).OrderBy(x => x).ToList();
                        return g.Select(x => new KeyValuePair<long, IReadOnlyList<long>>(x.Id, ids));
                    })
                    .ToDictionary(x => x.Key, x => x.Value);
                sameItemGroupTotalQuantities = sameItemGroups
                    .SelectMany(g =>
                    {
                        var total = g.Where(x => x.Quantity.HasValue).Sum(x => x.Quantity ?? 0m);
                        return g.Select(x => new KeyValuePair<long, decimal>(x.Id, total));
                    })
                    .ToDictionary(x => x.Key, x => x.Value);

                totalCount = await query.CountAsync(cancellationToken);
                var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
                if (pageIndex > totalPages) pageIndex = totalPages;
                items = await query
                    .OrderBy(x => x.SortOrder)
                    .ThenBy(x => x.Id)
                    .Skip((pageIndex - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync(cancellationToken);
            }

            ViewData["Title"] = "標單明細";
            ViewData["ActiveTab"] = "PROJECT_WORKFLOW_FORMS";
            ViewData["ProjectHeaderModuleName"] = "標單明細";
            ViewData["ProjectDetailNavigatorHideDefaultPrimaryAction"] = "true";
            ViewData["ProjectDetailNavigatorHideProjectQuickActions"] = "true";
            ViewBag.ProjectDetail = project;
            return View(new ProjectBidBoqDetailViewModel
            {
                Project = project,
                Items = items,
                SummaryItems = summaryItems,
                ViewMode = viewMode,
                GroupRefItemCode = groupRefItemCode,
                GroupItemName = groupItemName,
                GroupUnit = groupUnit,
                GroupSpecification = groupSpecification,
                Keyword = keyword,
                ItemKind = itemKind,
                Unit = unit,
                SourceFile = sourceFile,
                HasQuantity = hasQuantity,
                FormId = formId,
                CostItemIndex = costItemIndex,
                CostCategory = costCategory,
                ItemKindOptions = itemKindOptions,
                UnitOptions = unitOptions,
                SourceFileOptions = sourceFileOptions,
                UnitDisplayNames = unitDisplayNames,
                SameItemGroupIds = sameItemGroupIds,
                SameItemGroupTotalQuantities = sameItemGroupTotalQuantities,
                PageIndex = pageIndex,
                PageSize = pageSize,
                HasDocumentExtractedSource = hasDocumentExtractedSource,
                TotalCount = totalCount
            });
        }

        public sealed class SaveBidBoqPriceRequest
        {
            public int ProjectId { get; set; }
            public long BoqItemId { get; set; }
            public string? PriceInputMode { get; set; }
            public decimal? UnitPrice { get; set; }
            public decimal? Amount { get; set; }
            public string? SourceType { get; set; }
            public string? SourceName { get; set; }
            public string? SourceReference { get; set; }
            public string? Remark { get; set; }
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "request", PropertyName = nameof(SaveBidBoqPriceRequest.ProjectId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveBidBoqPrice([FromBody] SaveBidBoqPriceRequest request, CancellationToken cancellationToken)
        {
            if (request.ProjectId <= 0 || request.BoqItemId <= 0)
                return BadRequest(new { message = "缺少備標案或標單明細資料。" });

            var row = await _db.ProjectBidBoqItems
                .FirstOrDefaultAsync(x => x.Id == request.BoqItemId && x.ProjectId == request.ProjectId && x.IsActive, cancellationToken);
            if (row == null) return NotFound(new { message = "找不到指定的標單明細。" });

            var mode = string.Equals(request.PriceInputMode, "TOTAL_PRICE", StringComparison.OrdinalIgnoreCase)
                ? "TOTAL_PRICE"
                : "UNIT_PRICE";
            var sourceType = string.IsNullOrWhiteSpace(request.SourceType) ? "MANUAL" : request.SourceType.Trim().ToUpperInvariant();
            var sourceName = string.IsNullOrWhiteSpace(request.SourceName) ? null : request.SourceName.Trim();
            var sourceReference = string.IsNullOrWhiteSpace(request.SourceReference) ? null : request.SourceReference.Trim();
            var remark = string.IsNullOrWhiteSpace(request.Remark) ? null : request.Remark.Trim();

            if (request.UnitPrice is < 0 || request.Amount is < 0)
                return BadRequest(new { message = "單價或金額不可小於 0。" });

            decimal? unitPrice = request.UnitPrice;
            decimal? amount = request.Amount;
            if (mode == "UNIT_PRICE")
            {
                amount = unitPrice.HasValue && row.Quantity.HasValue
                    ? Math.Round(unitPrice.Value * row.Quantity.Value, 2, MidpointRounding.AwayFromZero)
                    : amount;
            }
            else if (amount.HasValue && row.Quantity is > 0)
            {
                unitPrice = Math.Round(amount.Value / row.Quantity.Value, 4, MidpointRounding.AwayFromZero);
            }

            row.PriceInputMode = mode;
            row.AdoptedUnitPrice = unitPrice;
            row.AdoptedAmount = amount;
            row.PriceSourceType = sourceType;
            row.PriceSourceName = sourceName;
            row.PriceSourceReference = sourceReference;
            row.PriceRemark = remark;

            await _db.SaveChangesAsync(cancellationToken);

            // 476: BOQ 價格儲存後，依 Mapping 回算成本分類金額與整份 BCA 預估成本。
            // PayloadJson 實際儲存的是 List<ProjectWorkflowCostItemEditDto>，不可反序列化成 ProjectWorkflowFormEditDto。
            var affectedFormIds = await _db.ProjectBidCostItemBoqItems.AsNoTracking()
                .Where(x => x.ProjectId == request.ProjectId && x.BoqItemId == row.Id)
                .Select(x => x.ProjectWorkflowFormId)
                .Distinct()
                .ToListAsync(cancellationToken);
            await RefreshBidCostAnalysisFromBoqPricingAsync(request.ProjectId, affectedFormIds, cancellationToken);

            return Json(new
            {
                ok = true,
                unitPrice = row.AdoptedUnitPrice,
                amount = row.AdoptedAmount,
                sourceType = row.PriceSourceType,
                sourceName = row.PriceSourceName,
                sourceReference = row.PriceSourceReference
            });
        }

        public sealed class SaveBidBoqGroupPriceRequest
        {
            public int ProjectId { get; set; }
            public List<long> BoqItemIds { get; set; } = new();
            public decimal? UnitPrice { get; set; }
            public string? SourceType { get; set; }
            public string? SourceName { get; set; }
            public string? SourceReference { get; set; }
            public string? Remark { get; set; }
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "request", PropertyName = nameof(SaveBidBoqGroupPriceRequest.ProjectId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveBidBoqGroupPrice([FromBody] SaveBidBoqGroupPriceRequest request, CancellationToken cancellationToken)
        {
            var ids = request.BoqItemIds.Where(x => x > 0).Distinct().ToList();
            if (request.ProjectId <= 0 || ids.Count == 0)
                return BadRequest(new { message = "缺少備標案或彙總工項資料。" });
            if (!request.UnitPrice.HasValue || request.UnitPrice < 0)
                return BadRequest(new { message = "請輸入有效的採用單價。" });

            var rows = await _db.ProjectBidBoqItems
                .Where(x => x.ProjectId == request.ProjectId && ids.Contains(x.Id) && x.IsActive)
                .ToListAsync(cancellationToken);
            if (rows.Count != ids.Count) return BadRequest(new { message = "部分標單明細不存在或已失效，請重新整理後再試。" });

            var sourceType = string.IsNullOrWhiteSpace(request.SourceType) ? "MANUAL" : request.SourceType.Trim().ToUpperInvariant();
            var sourceName = string.IsNullOrWhiteSpace(request.SourceName) ? null : request.SourceName.Trim();
            foreach (var row in rows)
            {
                row.PriceInputMode = "UNIT_PRICE";
                row.AdoptedUnitPrice = request.UnitPrice;
                row.AdoptedAmount = row.Quantity.HasValue
                    ? Math.Round(request.UnitPrice.Value * row.Quantity.Value, 2, MidpointRounding.AwayFromZero)
                    : null;
                row.PriceSourceType = sourceType;
                row.PriceSourceName = sourceName;
                row.PriceSourceReference = string.IsNullOrWhiteSpace(request.SourceReference) ? null : request.SourceReference.Trim();
                row.PriceRemark = string.IsNullOrWhiteSpace(request.Remark) ? null : request.Remark.Trim();
            }
            await _db.SaveChangesAsync(cancellationToken);

            // 476: 同類工項批次套價後，同步所有受影響的成本分類與版本預估成本。
            var affectedFormIds = await _db.ProjectBidCostItemBoqItems.AsNoTracking()
                .Where(x => x.ProjectId == request.ProjectId && ids.Contains(x.BoqItemId))
                .Select(x => x.ProjectWorkflowFormId)
                .Distinct()
                .ToListAsync(cancellationToken);
            await RefreshBidCostAnalysisFromBoqPricingAsync(request.ProjectId, affectedFormIds, cancellationToken);

            return Json(new
            {
                ok = true,
                itemCount = rows.Count,
                totalQuantity = rows.Where(x => x.Quantity.HasValue).Sum(x => x.Quantity ?? 0m),
                unitPrice = request.UnitPrice,
                amount = rows.Sum(x => x.AdoptedAmount ?? 0m)
            });
        }

        /// <summary>
        /// 486: 將 BOQ 已採用金額依 ProjectBidCostItemBoqItem Mapping 回算到 BCA「建議金額」。
        /// - SuggestedAmount：已輸入價格的 BOQ AdoptedAmount 小計（允許部分估價）。
        /// - Amount：PM 採用金額；未人工決定時跟隨 SuggestedAmount，已決定後不被 BOQ 回算覆蓋。
        /// - EstimatedCostAmount：所有成本分類採用金額的合計。
        /// </summary>
        private async Task RefreshBidCostAnalysisFromBoqPricingAsync(
            int projectId,
            IEnumerable<int>? requestedFormIds,
            CancellationToken cancellationToken)
        {
            if (projectId <= 0) return;

            var requestedIds = requestedFormIds?.Where(x => x > 0).Distinct().ToList();
            if (requestedFormIds != null && (requestedIds == null || requestedIds.Count == 0)) return;

            var formsQuery = _db.ProjectWorkflowForms
                .Where(x => x.ProjectId == projectId
                            && x.IsActive
                            && x.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis
                            && (x.StatusCode == ProjectWorkflowFormStatuses.Draft
                                || x.StatusCode == ProjectWorkflowFormStatuses.ReadyForSubmission));
            if (requestedIds is { Count: > 0 })
                formsQuery = formsQuery.Where(x => requestedIds.Contains(x.Id));

            var forms = await formsQuery.ToListAsync(cancellationToken);
            if (forms.Count == 0) return;

            var formIds = forms.Select(x => x.Id).ToList();
            var mappingRows = await _db.ProjectBidCostItemBoqItems.AsNoTracking()
                .Where(x => x.ProjectId == projectId && formIds.Contains(x.ProjectWorkflowFormId))
                .Select(x => new { x.ProjectWorkflowFormId, x.CostItemIndex, x.BoqItemId })
                .ToListAsync(cancellationToken);

            var mappedBoqIds = mappingRows.Select(x => x.BoqItemId).Distinct().ToList();
            var pricedAmounts = mappedBoqIds.Count == 0
                ? new Dictionary<long, decimal>()
                : await _db.ProjectBidBoqItems.AsNoTracking()
                    .Where(x => x.ProjectId == projectId
                                && mappedBoqIds.Contains(x.Id)
                                && x.IsActive
                                && x.AdoptedAmount.HasValue)
                    .ToDictionaryAsync(x => x.Id, x => x.AdoptedAmount!.Value, cancellationToken);

            var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var changed = false;

            foreach (var form in forms)
            {
                List<ProjectWorkflowCostItemEditDto> items;
                try
                {
                    items = JsonSerializer.Deserialize<List<ProjectWorkflowCostItemEditDto>>(form.PayloadJson ?? "[]", jsonOptions) ?? new();
                }
                catch
                {
                    // 舊資料若不是成本項目陣列，不在讀取流程破壞原始 Payload。
                    continue;
                }

                if (items.Count == 0)
                {
                    if (form.EstimatedCostAmount.HasValue)
                    {
                        form.EstimatedCostAmount = null;
                        form.EstimatedGrossProfitAmount = null;
                        form.EstimatedGrossMarginRate = null;
                        changed = true;
                    }
                    continue;
                }

                var formMappings = mappingRows
                    .Where(x => x.ProjectWorkflowFormId == form.Id)
                    .GroupBy(x => x.CostItemIndex)
                    .ToList();

                foreach (var group in formMappings)
                {
                    if (group.Key < 0 || group.Key >= items.Count) continue;
                    var item = items[group.Key];
                    // 486 backward compatibility：舊版以 LUMP_SUM 表示 PM 直接決定分類總價，升版後視為人工採用金額。
                    var legacyManual = string.Equals(ExtractAdaptiveMeta(item.Notes, "priceInputMode"), "LUMP_SUM", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(ExtractAdaptiveMeta(item.Notes, "amountDecisionSource"), "PROJECT_MANAGER", StringComparison.OrdinalIgnoreCase);
                    if (!item.IsAmountManuallyDecided && legacyManual && item.Amount.HasValue)
                        item.IsAmountManuallyDecided = true;

                    var amounts = group
                        .Select(x => pricedAmounts.TryGetValue(x.BoqItemId, out var amount) ? (decimal?)amount : null)
                        .Where(x => x.HasValue)
                        .Select(x => x!.Value)
                        .ToList();

                    // 486：分類層只保留「建議金額 / 採用金額」。
                    // SuggestedAmount 永遠反映目前已估價 BOQ AdoptedAmount 加總；若 PM 未人工決定，採用金額跟隨建議金額。
                    item.SuggestedAmount = amounts.Count > 0 ? amounts.Sum() : 0m;
                    if (!item.IsAmountManuallyDecided)
                        item.Amount = item.SuggestedAmount;
                    item.UnitPrice = null;
                    item.SourceReference = amounts.Count > 0
                        ? $"標單明細加總：{amounts.Count:N0} 筆已輸入價格"
                        : null;
                    item.Notes = SetAdaptiveMeta(item.Notes, "priceInputMode", "BOQ_SUM");
                    item.Notes = SetAdaptiveMeta(item.Notes, "priceSourceName", "標單明細逐筆價格加總");
                    item.Notes = SetAdaptiveMeta(item.Notes, "amountDecisionSource", item.IsAmountManuallyDecided ? "PROJECT_MANAGER" : "SUGGESTED_AMOUNT");
                }

                var total = items.Sum(x => x.Amount ?? x.SuggestedAmount ?? 0m);
                form.PayloadJson = JsonSerializer.Serialize(items);
                form.EstimatedCostAmount = total > 0m ? total : null;

                if (form.QuotationAmount.HasValue && form.QuotationAmount.Value > 0m && form.EstimatedCostAmount.HasValue)
                {
                    form.EstimatedGrossProfitAmount = form.QuotationAmount.Value - form.EstimatedCostAmount.Value;
                    form.EstimatedGrossMarginRate = decimal.Round(
                        form.EstimatedGrossProfitAmount.Value / form.QuotationAmount.Value * 100m,
                        4,
                        MidpointRounding.AwayFromZero);
                }
                else
                {
                    form.EstimatedGrossProfitAmount = null;
                    form.EstimatedGrossMarginRate = null;
                }

                if (form.StatusCode == ProjectWorkflowFormStatuses.ReadyForSubmission)
                {
                    form.StatusCode = ProjectWorkflowFormStatuses.Draft;
                    form.SignatureGeneratedAt = null;
                    form.SignaturePdfFileMasterId = null;
                }

                changed = true;
            }

            if (changed)
                await _db.SaveChangesAsync(cancellationToken);
        }

        private static string? ExtractAdaptiveMeta(string? notes, string key)
        {
            if (string.IsNullOrWhiteSpace(notes) || string.IsNullOrWhiteSpace(key)) return null;
            var token = $"[{key}=";
            var start = notes.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            if (start < 0) return null;
            start += token.Length;
            var end = notes.IndexOf(']', start);
            return end > start ? notes[start..end] : null;
        }

        private static string? ExtractAdaptiveMetaFromJsonBlock(string? notes, string key)
        {
            if (string.IsNullOrWhiteSpace(notes)) return null;
            const string startToken = "[[ADAPTIVE_SOURCING]]";
            const string endToken = "[[/ADAPTIVE_SOURCING]]";
            var start = notes.IndexOf(startToken, StringComparison.Ordinal);
            if (start < 0) return null;
            start += startToken.Length;
            var end = notes.IndexOf(endToken, start, StringComparison.Ordinal);
            if (end <= start) return null;
            try
            {
                using var doc = JsonDocument.Parse(notes[start..end]);
                if (doc.RootElement.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String)
                    return value.GetString();
            }
            catch { }
            return null;
        }

        private static string SetAdaptiveMeta(string? notes, string key, string? value)
        {
            var list = (notes ?? string.Empty).Split('；', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(x => !x.StartsWith($"[{key}=", StringComparison.OrdinalIgnoreCase)).ToList();
            if (!string.IsNullOrWhiteSpace(value)) list.Add($"[{key}={value}]");
            return string.Join("；", list);
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "projectId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateQuotationAuthorizationVersion(int projectId, CancellationToken cancellationToken)
        {
            try
            {
                var id = await _formService.CreateQuotationAuthorizationVersionAsync(projectId, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "已建立新版報價授權單草稿，上一版完整保留。";
                return RedirectToAction(nameof(Form), new { projectId, formTypeCode = ProjectWorkflowFormTypes.QuotationAuthorization, id });
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(QuotationAuthorizations), new { projectId });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "projectId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBidCostAnalysisVersion(int projectId, CancellationToken cancellationToken)
        {
            try
            {
                var id = await _formService.CreateBidCostAnalysisVersionAsync(projectId, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "已建立新版工程投標成本分析表草稿，上一版完整保留。";
                return RedirectToAction(nameof(Form), new { projectId, formTypeCode = ProjectWorkflowFormTypes.BidCostAnalysis, id });
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(BidCostAnalyses), new { projectId });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Form(int projectId, string formTypeCode, int? id, CancellationToken cancellationToken)
        {
            try
            {
                var model = id.HasValue
                    ? await _formService.GetForEditAsync(id.Value, cancellationToken) ?? throw new KeyNotFoundException("找不到指定的流程表單版本。")
                    : await _formService.GetOrCreateAsync(projectId, formTypeCode, GetCurrentEmployeeId(), cancellationToken);
                if (model.ProjectId != projectId || !string.Equals(model.FormTypeCode, formTypeCode, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("表單版本與備標案件不一致。");

                // 476: 直接開啟成本分析時，也同步既有 BOQ 價格，避免分類金額與預估成本仍顯示 0。
                if (model.Id.HasValue
                    && string.Equals(model.FormTypeCode, ProjectWorkflowFormTypes.BidCostAnalysis, StringComparison.OrdinalIgnoreCase))
                {
                    await RefreshBidCostAnalysisFromBoqPricingAsync(projectId, new[] { model.Id.Value }, cancellationToken);
                    model = await _formService.GetForEditAsync(model.Id.Value, cancellationToken)
                        ?? throw new KeyNotFoundException("找不到指定的流程表單版本。");
                }

                await ApplyMappedBoqQuantitiesAsync(model, cancellationToken);
                await RehydrateAsync(model, cancellationToken);
                return View(GetFormViewName(model.FormTypeCode), model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index), new { projectId });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> BidCostBoqDetails(int projectId, int formId, int costItemIndex, CancellationToken cancellationToken)
        {
            if (projectId <= 0 || formId <= 0 || costItemIndex < 0)
                return BadRequest(new { message = "缺少工程投標成本分析表或成本項目資料。" });

            var form = await _db.ProjectWorkflowForms.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == formId && x.ProjectId == projectId && x.IsActive, cancellationToken);
            if (form == null || !string.Equals(form.FormTypeCode, ProjectWorkflowFormTypes.BidCostAnalysis, StringComparison.OrdinalIgnoreCase))
                return NotFound(new { message = "找不到指定的工程投標成本分析表。" });

            var rows = await (from map in _db.ProjectBidCostItemBoqItems.AsNoTracking()
                              join boq in _db.ProjectBidBoqItems.AsNoTracking() on map.BoqItemId equals boq.Id
                              where map.ProjectId == projectId
                                    && map.ProjectWorkflowFormId == formId
                                    && map.CostItemIndex == costItemIndex
                                    && boq.IsActive
                              orderby boq.SortOrder
                              select new
                              {
                                  boq.Id,
                                  boq.SortOrder,
                                  boq.ItemNo,
                                  boq.RefItemCode,
                                  boq.ItemName,
                                  boq.Unit,
                                  Quantity = map.AllocatedQuantity ?? boq.Quantity,
                                  boq.ItemKind,
                                  boq.AdoptedUnitPrice,
                                  boq.AdoptedAmount,
                                  boq.PriceSourceType,
                                  boq.PriceSourceName,
                                  boq.PriceSourceReference,
                                  boq.Remark,
                                  boq.SourceFile
                              }).ToListAsync(cancellationToken);

            var units = rows.Where(x => !string.IsNullOrWhiteSpace(x.Unit)).Select(x => x.Unit!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            decimal? totalQuantity = units.Count <= 1 ? rows.Where(x => x.Quantity.HasValue).Sum(x => x.Quantity ?? 0m) : null;
            return Json(new { rows, count = rows.Count, unit = units.Count == 1 ? units[0] : null, totalQuantity });
        }

        public sealed class SaveBidCostItemRequest
        {
            public int ProjectId { get; set; }
            public int FormId { get; set; }
            public int ItemIndex { get; set; }
            public ProjectWorkflowCostItemEditDto Item { get; set; } = new();
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "request", PropertyName = nameof(SaveBidCostItemRequest.ProjectId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveBidCostItem([FromBody] SaveBidCostItemRequest request, CancellationToken cancellationToken)
        {
            if (request.ProjectId <= 0 || request.FormId <= 0 || request.ItemIndex < 0)
                return BadRequest(new { message = "缺少工程投標成本分析表或成本項目資料。" });

            try
            {
                var form = await _formService.GetForEditAsync(request.FormId, cancellationToken)
                    ?? throw new KeyNotFoundException("找不到指定的工程投標成本分析表。");

                if (form.ProjectId != request.ProjectId
                    || !string.Equals(form.FormTypeCode, ProjectWorkflowFormTypes.BidCostAnalysis, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("成本項目與工程投標成本分析表不一致。");

                // 397：允許人工 Drawer 新增項目使用同一個單筆儲存 API。
                // ItemIndex == Count 代表 append；大於 Count 才視為無效索引。
                if (request.ItemIndex > form.CostItems.Count)
                    throw new InvalidOperationException("找不到指定的成本項目。");

                // 495：建議金額必須由既有成本明細（BOQ Mapping）的已採用金額重新計算，
                // 不信任 Drawer Payload；無明細關聯時明確為 0。
                var mappedAmounts = await (from map in _db.ProjectBidCostItemBoqItems.AsNoTracking()
                                           join boq in _db.ProjectBidBoqItems.AsNoTracking() on map.BoqItemId equals boq.Id
                                           where map.ProjectId == request.ProjectId
                                                 && map.ProjectWorkflowFormId == request.FormId
                                                 && map.CostItemIndex == request.ItemIndex
                                                 && boq.IsActive
                                                 && boq.AdoptedAmount.HasValue
                                           select boq.AdoptedAmount!.Value)
                    .ToListAsync(cancellationToken);
                request.Item.SuggestedAmount = mappedAmounts.Count > 0 ? mappedAmounts.Sum() : 0m;
                if (!request.Item.IsAmountManuallyDecided || !request.Item.Amount.HasValue)
                {
                    request.Item.Amount = request.Item.SuggestedAmount;
                    request.Item.IsAmountManuallyDecided = false;
                }
                request.Item.Notes = SetAdaptiveMeta(
                    request.Item.Notes,
                    "amountDecisionSource",
                    request.Item.IsAmountManuallyDecided ? "PROJECT_MANAGER" : "SUGGESTED_AMOUNT");

                if (request.ItemIndex == form.CostItems.Count)
                    form.CostItems.Add(request.Item);
                else
                    form.CostItems[request.ItemIndex] = request.Item;

                var entity = await _db.ProjectWorkflowForms
                    .FirstOrDefaultAsync(x => x.Id == request.FormId && x.IsActive, cancellationToken)
                    ?? throw new KeyNotFoundException("找不到指定的工程投標成本分析表。");

                if (entity.ProjectId != request.ProjectId
                    || !string.Equals(entity.FormTypeCode, ProjectWorkflowFormTypes.BidCostAnalysis, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("成本項目與工程投標成本分析表不一致。");

                if (entity.StatusCode is not (ProjectWorkflowFormStatuses.Draft or ProjectWorkflowFormStatuses.ReadyForSubmission))
                    throw new InvalidOperationException("工程投標成本分析表送出紙本簽核後即鎖定；只有草稿或待送簽狀態可以更新成本項目。");
                if (entity.StatusCode == ProjectWorkflowFormStatuses.ReadyForSubmission)
                {
                    entity.StatusCode = ProjectWorkflowFormStatuses.Draft;
                    entity.SignatureGeneratedAt = null;
                    entity.SignaturePdfFileMasterId = null;
                }

                var cleanItems = form.CostItems
                    .Where(x => !string.IsNullOrWhiteSpace(x.ItemName)
                                || x.SuggestedAmount.HasValue
                                || x.Amount.HasValue)
                    .Select(x =>
                    {
                        var suggested = x.SuggestedAmount ?? (x.IsAmountManuallyDecided ? 0m : x.Amount);
                        var adopted = x.IsAmountManuallyDecided && x.Amount.HasValue
                            ? x.Amount
                            : suggested;
                        return new ProjectWorkflowCostItemEditDto
                        {
                            ItemName = x.ItemName?.Trim(),
                            SuggestedAmount = suggested,
                            Amount = adopted,
                            IsAmountManuallyDecided = x.IsAmountManuallyDecided && x.Amount.HasValue,
                            Unit = x.Unit?.Trim(),
                            Quantity = x.Quantity,
                            UnitPrice = x.UnitPrice,
                            Category = x.Category?.Trim(),
                            SourceReference = x.SourceReference?.Trim(),
                            Notes = x.Notes?.Trim()
                        };
                    })
                    .ToList();

                entity.PayloadJson = JsonSerializer.Serialize(cleanItems);
                var total = cleanItems
                    .Select(x => x.Amount ?? 0m)
                    .Where(x => x > 0m)
                    .Sum();
                entity.EstimatedCostAmount = total > 0m ? total : null;

                if (entity.QuotationAmount.HasValue
                    && entity.QuotationAmount.Value > 0m
                    && entity.EstimatedCostAmount.HasValue)
                {
                    entity.EstimatedGrossProfitAmount = entity.QuotationAmount.Value - entity.EstimatedCostAmount.Value;
                    entity.EstimatedGrossMarginRate = decimal.Round(
                        entity.EstimatedGrossProfitAmount.Value / entity.QuotationAmount.Value * 100m,
                        4,
                        MidpointRounding.AwayFromZero);
                }
                else
                {
                    entity.EstimatedGrossProfitAmount = null;
                    entity.EstimatedGrossMarginRate = null;
                }

                entity.UpdatedAt = DateTime.UtcNow;
                entity.UpdatedById = GetCurrentEmployeeId();
                await _db.SaveChangesAsync(cancellationToken);

                var saved = await _formService.GetForEditAsync(entity.Id, cancellationToken);
                var savedItem = saved?.CostItems.ElementAtOrDefault(request.ItemIndex);

                return Ok(new
                {
                    ok = true,
                    formId = entity.Id,
                    estimatedCostAmount = saved?.EstimatedCostAmount,
                    item = savedItem
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "model", PropertyName = nameof(ProjectWorkflowFormEditDto.ProjectId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(ProjectWorkflowFormEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                await RehydrateAsync(model, cancellationToken);
                return View(GetFormViewName(model.FormTypeCode), model);
            }

            try
            {
                await ApplyMappedBoqQuantitiesAsync(model, cancellationToken);
                var id = await _formService.SaveAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = $"{ProjectWorkflowFormTypes.GetName(model.FormTypeCode)}已儲存。";
                var saved = await _formService.GetForEditAsync(id, cancellationToken);
                return RedirectToAction(nameof(Form), new { projectId = model.ProjectId, formTypeCode = saved?.FormTypeCode ?? model.FormTypeCode, id = saved?.Id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await RehydrateAsync(model, cancellationToken);
                return View(GetFormViewName(model.FormTypeCode), model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "projectId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Submit(int id, int projectId, CancellationToken cancellationToken)
        {
            try
            {
                await _formService.SubmitAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "流程表單已送紙本簽核，送簽後不可編輯或刪除。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }
            return RedirectToAction(nameof(Index), new { projectId });
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "projectId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(50L * 1024L * 1024L)]
        public async Task<IActionResult> Approve(int id, int projectId, IFormFile? approvalFile, CancellationToken cancellationToken)
        {
            try
            {
                var isLocal = SystemCompleteTestEnvironment.IsLocalOrDevelopment(_webHostEnvironment, Request);
                var form = await _formService.GetForEditAsync(id, cancellationToken)
                    ?? throw new KeyNotFoundException("找不到指定的流程表單。");
                if (form.ProjectId != projectId) throw new InvalidOperationException("表單與專案資料不一致。");
                if (!form.CanApprove) throw new InvalidOperationException("只有已送簽的表單可以核准。");

                var requireApprovalPdf = !isLocal || string.Equals(form.FormTypeCode, ProjectWorkflowFormTypes.BidCostAnalysis, StringComparison.OrdinalIgnoreCase);
                if (requireApprovalPdf)
                {
                    if (approvalFile == null || approvalFile.Length <= 0)
                        throw new InvalidOperationException("核准時必須同步上傳已完成紙本簽核的掃描 PDF；Local / Development 測試環境可略過。");
                    if (!string.Equals(Path.GetExtension(approvalFile.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("已簽核文件目前僅接受 PDF 格式。");
                    await using (var signatureStream = approvalFile.OpenReadStream())
                    {
                        var header = new byte[5];
                        var read = await signatureStream.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
                        if (read != 5 || System.Text.Encoding.ASCII.GetString(header) != "%PDF-")
                            throw new InvalidOperationException("上傳檔案不是有效的 PDF 文件。");
                    }

                    var items = new List<(Stream Content, string FileName, string? ContentType, long Length)>
                    {
                        (approvalFile.OpenReadStream(), approvalFile.FileName, approvalFile.ContentType, approvalFile.Length)
                    };
                    try
                    {
                        await _attachmentService.UploadManyAsync(WorkflowFormAttachmentType, id, ApprovalDocumentCategory,
                            "核准時同步上傳之紙本簽核掃描 PDF（各版本獨立保存）", items, GetCurrentUserId(), cancellationToken);
                    }
                    finally
                    {
                        foreach (var item in items) await item.Content.DisposeAsync();
                    }
                }

                await _formService.ApproveAsync(id, GetCurrentEmployeeId(), requireApprovalPdf, cancellationToken);
                if (requireApprovalPdf)
                {
                    var approvedFile = await GetLatestApprovalDocumentAsync(id, cancellationToken);
                    if (approvedFile != null)
                    {
                        var entity = await _db.ProjectWorkflowForms.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
                        if (entity != null)
                        {
                            entity.ApprovedPdfFileMasterId = approvedFile.FileMasterId;
                            await _db.SaveChangesAsync(cancellationToken);
                        }
                    }
                }
                TempData["ProjectSuccess"] = "流程表單已核准，紙本簽核文件與版本歷程已保留。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }
            var current = await _formService.GetForEditAsync(id, cancellationToken);
            return current == null
                ? RedirectToAction(nameof(Index), new { projectId })
                : RedirectToAction(nameof(Form), new { projectId, formTypeCode = current.FormTypeCode, id });
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "projectId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Return(int id, int projectId, string? reason, CancellationToken cancellationToken)
        {
            try
            {
                await _formService.ReturnAsync(id, reason, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "工程投標成本分析版本已退回並作廢；如需修正請建立下一版本。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }
            return RedirectToAction(nameof(Index), new { projectId });
        }

        // 290：紙本簽核檔案只能在「核准」Modal 一次完成；保留舊 Action 僅供舊連結相容，不再提供獨立上傳。
        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "projectId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadApprovalDocument(int id, int projectId, IFormFile? approvalFile, CancellationToken cancellationToken)
        {
            this.SetErrorMessage(new InvalidOperationException("紙本簽核檔案已整合到「核准」視窗，請由核准 Modal 上傳；重新上傳會新增版本並保留舊檔備查。"));
            var current = await _formService.GetForEditAsync(id, cancellationToken);
            return RedirectToAction(nameof(Form), new { projectId, formTypeCode = current?.FormTypeCode, id });
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Preview(int id, int projectId, CancellationToken cancellationToken)
        {
            var model = await _formService.GetForEditAsync(id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的流程表單。");
            if (model.ProjectId != projectId) return NotFound();

            if (string.Equals(model.FormTypeCode, ProjectWorkflowFormTypes.QuotationAuthorization, StringComparison.OrdinalIgnoreCase))
            {
                var printModel = await BuildQuotationAuthorizationPrintDtoAsync(model, autoPrint: false, cancellationToken);
                return View("QuotationAuthorizationPdf", printModel);
            }

            ViewData["WorkflowFormPreviewOnly"] = "true";
            await RehydrateAsync(model, cancellationToken);
            return View(GetFormViewName(model.FormTypeCode), model);
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Print(int id, int projectId, bool signature = false, CancellationToken cancellationToken = default)
        {
            var model = await _formService.GetForEditAsync(id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的流程表單。");
            if (model.ProjectId != projectId) return NotFound();

            if (string.Equals(model.FormTypeCode, ProjectWorkflowFormTypes.BidCostAnalysis, StringComparison.OrdinalIgnoreCase)
                && model.SignaturePdfFileMasterId.HasValue
                && model.StatusCode is ProjectWorkflowFormStatuses.ReadyForSubmission or ProjectWorkflowFormStatuses.Submitted)
            {
                var snapshot = await _attachmentService.DownloadAsync(WorkflowFormAttachmentType, id, model.SignaturePdfFileMasterId.Value, GetCurrentUserId(), HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString(), cancellationToken);
                var snapshotToken = await _pdfPreviewStore.SaveBytesAsync(snapshot.Content.ToArray(), snapshot.FileName, GetCurrentUserId(), cancellationToken);
                return RedirectToAction("Index", "PdfViewer", new { area = "", token = snapshotToken });
            }

            if (string.Equals(model.StatusCode, ProjectWorkflowFormStatuses.Approved, StringComparison.OrdinalIgnoreCase))
            {
                var signed = await GetLatestApprovalDocumentAsync(model.Id ?? id, cancellationToken)
                    ?? throw new InvalidOperationException("此核准版本找不到紙本簽核掃描 PDF，無法列印正式版本。");
                var result = await _attachmentService.DownloadAsync(WorkflowFormAttachmentType, id, signed.FileMasterId, GetCurrentUserId(), HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString(), cancellationToken);
                var token = await _pdfPreviewStore.SaveBytesAsync(result.Content.ToArray(), result.FileName, GetCurrentUserId(), cancellationToken);
                return RedirectToAction("Index", "PdfViewer", new { area = "", token });
            }

            if (string.Equals(model.FormTypeCode, ProjectWorkflowFormTypes.QuotationAuthorization, StringComparison.OrdinalIgnoreCase))
            {
                var printModel = await BuildQuotationAuthorizationPrintDtoAsync(model, autoPrint: false, cancellationToken);
                return View("QuotationAuthorizationPdf", printModel);
            }

            if (string.Equals(model.FormTypeCode, ProjectWorkflowFormTypes.BidCostAnalysis, StringComparison.OrdinalIgnoreCase))
            {
                if (signature && model.StatusCode != ProjectWorkflowFormStatuses.Draft)
                    throw new InvalidOperationException("只有草稿版本可以產生新的紙本簽核版。");
                ViewData["BidCostSignatureMode"] = signature ? "true" : "false";
                await RehydrateAsync(model, cancellationToken);
                return View("BidCostAnalysisPdf", model);
            }

            ViewData["WorkflowFormPreviewOnly"] = "true";
            ViewData["WorkflowFormPrintMode"] = "true";
            await RehydrateAsync(model, cancellationToken);
            return View(GetFormViewName(model.FormTypeCode), model);
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> Download(int id, int projectId, CancellationToken cancellationToken)
        {
            var model = await _formService.GetForEditAsync(id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的流程表單。");
            if (model.ProjectId != projectId) return NotFound();
            if (!string.Equals(model.StatusCode, ProjectWorkflowFormStatuses.Approved, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("只有已核准版本可以下載正式簽核文件；草稿／送簽中版本請使用預覽或列印。 ");

            var signed = await GetLatestApprovalDocumentAsync(id, cancellationToken)
                ?? throw new InvalidOperationException("此核准版本找不到紙本簽核掃描 PDF，無法下載正式版本。");
            var result = await _attachmentService.DownloadAsync(WorkflowFormAttachmentType, id, signed.FileMasterId, GetCurrentUserId(), HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString(), cancellationToken);
            return File(result.Content.ToArray(), result.ContentType, result.FileName);
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(15L * 1024L * 1024L)]
        public async Task<IActionResult> StoreGeneratedPdf(int id, int projectId, IFormFile? pdf, bool autoPrint = false, bool signatureSnapshot = false, CancellationToken cancellationToken = default)
        {
            var model = await _formService.GetForEditAsync(id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的流程表單。");
            if (model.ProjectId != projectId) return NotFound();
            var supportsGeneratedPdf =
                string.Equals(model.FormTypeCode, ProjectWorkflowFormTypes.QuotationAuthorization, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(model.FormTypeCode, ProjectWorkflowFormTypes.BidCostAnalysis, StringComparison.OrdinalIgnoreCase);
            if (!supportsGeneratedPdf)
                return BadRequest(new { ok = false, message = "此表單目前尚未提供正式 PDF 預覽。" });
            if (pdf == null || pdf.Length <= 0 || pdf.Length > 14L * 1024L * 1024L)
                return BadRequest(new { ok = false, message = "PDF 檔案無效或超過 14MB。" });
            if (!string.Equals(pdf.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { ok = false, message = "只接受 PDF 文件。" });

            await using var stream = new MemoryStream();
            await pdf.CopyToAsync(stream, cancellationToken);
            if (stream.Length < 5 || System.Text.Encoding.ASCII.GetString(stream.ToArray(), 0, 5) != "%PDF-")
                return BadRequest(new { ok = false, message = "產生內容不是有效的 PDF。" });

            if (signatureSnapshot)
            {
                if (!string.Equals(model.FormTypeCode, ProjectWorkflowFormTypes.BidCostAnalysis, StringComparison.OrdinalIgnoreCase))
                    return BadRequest(new { ok = false, message = "只有工程投標成本分析表支援簽核版 Snapshot。" });
                if (model.StatusCode != ProjectWorkflowFormStatuses.Draft)
                    return BadRequest(new { ok = false, message = "只有草稿版本可以產生簽核版。" });
                stream.Position = 0;
                var snapshotName = $"工程投標成本分析表_{model.FormNo}_V{model.VersionNo:00}_簽核版.pdf";
                var uploadItems = new List<(Stream Content, string FileName, string? ContentType, long Length)>
                {
                    (new MemoryStream(stream.ToArray()), snapshotName, "application/pdf", stream.Length)
                };
                try
                {
                    await _attachmentService.UploadManyAsync(WorkflowFormAttachmentType, id, "SIGNATURE_SNAPSHOT", "紙本送簽前固定版本 Snapshot", uploadItems, GetCurrentUserId(), cancellationToken);
                }
                finally
                {
                    foreach (var item in uploadItems) await item.Content.DisposeAsync();
                }
                var snapshots = await _attachmentService.GetListAsync(WorkflowFormAttachmentType, id, cancellationToken);
                var snapshot = snapshots.Where(x => string.Equals(x.FileCategory, "SIGNATURE_SNAPSHOT", StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.CreatedAt).FirstOrDefault()
                    ?? throw new InvalidOperationException("簽核版 PDF 儲存失敗。");
                await _formService.MarkReadyForSubmissionAsync(id, snapshot.FileMasterId, GetCurrentEmployeeId(), cancellationToken);
            }

            var safeNo = string.IsNullOrWhiteSpace(model.FormNo) ? $"BID-{projectId}" : model.FormNo.Trim();
            var documentName = string.Equals(model.FormTypeCode, ProjectWorkflowFormTypes.BidCostAnalysis, StringComparison.OrdinalIgnoreCase)
                ? "工程投標成本分析表"
                : "報價授權單";
            var fileName = $"{documentName}_{safeNo}_V{model.VersionNo:00}.pdf";
            var token = await _pdfPreviewStore.SaveBytesAsync(stream.ToArray(), fileName, GetCurrentUserId(), cancellationToken);
            var viewerUrl = Url.Action("Index", "PdfViewer", new { area = "", token, autoPrint = autoPrint ? "true" : null });
            return Ok(new { ok = true, viewerUrl });
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "projectId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, int projectId, CancellationToken cancellationToken)
        {
            try
            {
                await _formService.DeleteAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "草稿表單已實體刪除。";
            }
            catch (Exception ex) { this.SetErrorMessage(ex); }
            return RedirectToAction(nameof(Index), new { projectId });
        }

        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "projectId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Void(int id, int projectId, string? reason, string? voidType, CancellationToken cancellationToken)
        {
            try
            {
                await _formService.VoidAsync(id, reason, voidType, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "表單已作廢並保留歷程。";
            }
            catch (Exception ex) { this.SetErrorMessage(ex); }
            var current = await _formService.GetForEditAsync(id, cancellationToken);
            return current == null
                ? RedirectToAction(nameof(Index), new { projectId })
                : RedirectToAction(nameof(Form), new { projectId, formTypeCode = current.FormTypeCode });
        }

        [ProjectPermission(ProjectPermissionCodes.ViewProjectDetails, ProjectResourceType.Project, "projectId")]
        [HttpGet]
        public async Task<IActionResult> DownloadApprovalDocument(int id, int projectId, int fileMasterId, CancellationToken cancellationToken)
        {
            try
            {
                var result = await _attachmentService.DownloadAsync(WorkflowFormAttachmentType, id, fileMasterId, GetCurrentUserId(), HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString(), cancellationToken);
                return File(result.Content.ToArray(), result.ContentType, result.FileName);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Index), new { projectId });
            }
        }

        // 290：簽核文件屬稽核證據，不做物理覆蓋或刪除；新上傳以新版本保存。
        [ProjectPermission(ProjectPermissionCodes.ChangeProjectStatus, ProjectResourceType.Project, "projectId")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteApprovalDocument(int id, int projectId, int fileMasterId, CancellationToken cancellationToken)
        {
            this.SetErrorMessage(new InvalidOperationException("簽核文件版本需保留備查，不提供刪除；如需更正請在核准視窗重新上傳新版 PDF。"));
            var current = await _formService.GetForEditAsync(id, cancellationToken);
            return RedirectToAction(nameof(Form), new { projectId, formTypeCode = current?.FormTypeCode, id });
        }

        private async Task<ProjectBusinessAttachmentDto?> GetLatestApprovalDocumentAsync(int formId, CancellationToken cancellationToken)
        {
            var attachments = await _attachmentService.GetListAsync(WorkflowFormAttachmentType, formId, cancellationToken);
            return attachments
                .Where(x => string.Equals(x.FileCategory, ApprovalDocumentCategory, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefault();
        }

        private async Task<QuotationAuthorizationPrintDto> BuildQuotationAuthorizationPrintDtoAsync(ProjectWorkflowFormEditDto form, bool autoPrint, CancellationToken cancellationToken)
        {
            var project = await _projectService.GetByIdAsync(form.ProjectId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的備標專案。");

            var owner = project.OwnerID.HasValue
                ? await _projectService.GetVendorLookupOptionByIdAsync(project.OwnerID.Value, cancellationToken)
                : null;
            var customer = project.OrdererID.HasValue
                ? await _projectService.GetVendorLookupOptionByIdAsync(project.OrdererID.Value, cancellationToken)
                : null;

            return new QuotationAuthorizationPrintDto
            {
                FormId = form.Id ?? 0,
                ProjectId = form.ProjectId,
                FormNo = form.FormNo ?? string.Empty,
                VersionNo = form.VersionNo,
                ProjectNo = project.ProjectNo,
                ProjectName = project.ProjectNameCN,
                BidNo = project.BidNo ?? string.Empty,
                BidName = project.BidName ?? form.ProjectNameSnapshot ?? string.Empty,
                OwnerName = owner?.Name ?? string.Empty,
                CustomerName = customer?.Name ?? string.Empty,
                TenderAgency = project.TenderAgency ?? form.TenderAgencySnapshot ?? string.Empty,
                ProjectManagerName = project.ProjectManagerName ?? string.Empty,
                City = project.City ?? string.Empty,
                District = project.District ?? string.Empty,
                Country = project.Country ?? string.Empty,
                Address = project.Address ?? string.Empty,
                BidDate = form.BidDate ?? project.BidDate,
                BidDueDate = form.BidDueDate ?? project.BidDueDate,
                BidOpeningDate = form.BidOpeningDate ?? project.BidOpeningDate,
                QuotationAmount = form.QuotationAmount ?? form.BidAmount ?? project.BidAmount,
                CurrencyName = project.OriginalCurrencyName ?? "TWD",
                Notes = form.Notes ?? string.Empty,
                GeneratedAt = GetTaipeiNow(),
                AutoPrint = autoPrint
            };
        }

        private static DateTime GetTaipeiNow()
        {
            foreach (var timeZoneId in new[] { "Taipei Standard Time", "Asia/Taipei" })
            {
                try
                {
                    return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(timeZoneId));
                }
                catch (TimeZoneNotFoundException) { }
                catch (InvalidTimeZoneException) { }
            }

            return DateTime.UtcNow.AddHours(8);
        }

        private async Task ApplyMappedBoqQuantitiesAsync(ProjectWorkflowFormEditDto model, CancellationToken cancellationToken)
        {
            // 486：保留既有方法名稱以避免擴大異動，但責任已改為「依 BOQ 採用金額回填建議金額」。
            // 成本分析分類層不再加總 Unit / Quantity / UnitPrice。
            if (!model.Id.HasValue
                || !string.Equals(model.FormTypeCode, ProjectWorkflowFormTypes.BidCostAnalysis, StringComparison.OrdinalIgnoreCase)
                || model.CostItems.Count == 0)
                return;

            var rows = await (from map in _db.ProjectBidCostItemBoqItems.AsNoTracking()
                              join boq in _db.ProjectBidBoqItems.AsNoTracking() on map.BoqItemId equals boq.Id
                              where map.ProjectId == model.ProjectId
                                    && map.ProjectWorkflowFormId == model.Id.Value
                                    && boq.IsActive
                              select new
                              {
                                  map.CostItemIndex,
                                  boq.AdoptedAmount
                              }).ToListAsync(cancellationToken);

            foreach (var group in rows.GroupBy(x => x.CostItemIndex))
            {
                if (group.Key < 0 || group.Key >= model.CostItems.Count) continue;

                var item = model.CostItems[group.Key];
                var legacyManual = string.Equals(ExtractAdaptiveMeta(item.Notes, "priceInputMode"), "LUMP_SUM", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(ExtractAdaptiveMeta(item.Notes, "amountDecisionSource"), "PROJECT_MANAGER", StringComparison.OrdinalIgnoreCase);
                if (!item.IsAmountManuallyDecided && legacyManual && item.Amount.HasValue)
                    item.IsAmountManuallyDecided = true;

                var pricedAmounts = group
                    .Where(x => x.AdoptedAmount.HasValue)
                    .Select(x => x.AdoptedAmount!.Value)
                    .ToList();

                item.SuggestedAmount = pricedAmounts.Count > 0 ? pricedAmounts.Sum() : 0m;
                if (!item.IsAmountManuallyDecided)
                    item.Amount = item.SuggestedAmount;
            }

            var total = model.CostItems
                .Select(x => x.Amount ?? x.SuggestedAmount ?? 0m)
                .Where(x => x > 0m)
                .ToList();
            model.EstimatedCostAmount = total.Count > 0 ? total.Sum() : null;
        }

        private async Task RehydrateAsync(ProjectWorkflowFormEditDto model, CancellationToken cancellationToken)
        {
            ViewData["ActiveTab"] = "PROJECT_WORKFLOW_FORMS";
            var project = await _projectService.GetByIdAsync(model.ProjectId, cancellationToken);
            ViewBag.ProjectDetail = project;
            ViewData["IsLocalOrDevelopmentEnvironment"] = SystemCompleteTestEnvironment.IsLocalOrDevelopment(_webHostEnvironment, Request) ? "true" : "false";
            var currentQuotation = model.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis
                ? await _formService.GetCurrentQuotationAuthorizationAsync(model.ProjectId, cancellationToken)
                : null;
            ViewData["WorkflowFormLockedByQuotationApproval"] = model.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis
                && string.Equals(currentQuotation?.StatusCode, ProjectWorkflowFormStatuses.Approved, StringComparison.OrdinalIgnoreCase)
                    ? "true" : "false";
            if (model.ReferencedQuotationAuthorizationFormId.HasValue)
            {
                var referencedQuotation = await _formService.GetForEditAsync(model.ReferencedQuotationAuthorizationFormId.Value, cancellationToken);
                ViewData["ReferencedQuotationAuthorizationLabel"] = referencedQuotation == null
                    ? string.Empty
                    : $"V{referencedQuotation.VersionNo:00}（{referencedQuotation.FormNo}）";
            }
            else
            {
                ViewData["ReferencedQuotationAuthorizationLabel"] = string.Empty;
            }
            ViewBag.ApprovalAttachments = model.Id.HasValue
                ? await _attachmentService.GetListAsync(WorkflowFormAttachmentType, model.Id.Value, cancellationToken)
                : Array.Empty<ProjectBusinessAttachmentDto>();
            ViewBag.BidOpeningResultOptions = new List<SelectListItem>
            {
                new("請選擇", ""),
                new("得標", "AWARDED"),
                new("未得標", "LOST")
            };
            ViewBag.BidClosingReasonOptions = new List<SelectListItem>
            {
                new("請選擇", ""),
                new("取消投標", "CANCELLED"),
                new("不投標", "NO_BID"),
                new("作廢", "VOID")
            };
            ViewBag.BidResultOptions = ViewBag.BidOpeningResultOptions;
        }


        private static string GetFormViewName(string formTypeCode)
            => formTypeCode switch
            {
                ProjectWorkflowFormTypes.QuotationAuthorization => "QuotationAuthorization",
                ProjectWorkflowFormTypes.ProjectAuthorization => "ProjectAuthorization",
                _ => "Form"
            };

        private string? GetCurrentUserId()
            => User.FindFirstValue(ClaimTypes.NameIdentifier);

        private long? GetCurrentEmployeeId()
        {
            var rawEmployeeId = User.FindFirst("EmployeeID")?.Value ?? User.FindFirst("EmployeeId")?.Value;
            if (long.TryParse(rawEmployeeId, out var employeeId) && _db.Employees.AsNoTracking().Any(x => x.Id == employeeId))
                return employeeId;

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!string.IsNullOrWhiteSpace(userId))
            {
                var profileEmployeeId = _db.UserProfiles.AsNoTracking().Where(x => x.UserId == userId && x.IsActive).Select(x => (long?)x.EmployeeId).FirstOrDefault();
                if (profileEmployeeId.HasValue) return profileEmployeeId.Value;
            }

            var email = User.FindFirst(ClaimTypes.Email)?.Value ?? User.FindFirst("email")?.Value ?? User.Identity?.Name;
            if (!string.IsNullOrWhiteSpace(email))
                return _db.Employees.AsNoTracking().Where(x => x.Email == email && x.IsActive).Select(x => (long?)x.Id).FirstOrDefault();
            return null;
        }
    }
}
