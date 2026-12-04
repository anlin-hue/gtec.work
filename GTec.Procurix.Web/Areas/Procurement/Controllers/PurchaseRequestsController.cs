using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using GTec.Application.Common.Models;
using GTec.Application.Procurement.PR;
using GTec.Application.Procurement.PR.Dtos;
using GTec.Domain.Authorization;
using GTec.Domain.Entities;
using GTec.Domain.Identity;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using GTec.Procurix.Web.Authorization;
using GTec.Procurix.Web.Areas.Procurement.Models;

namespace GTec.Procurix.Web.Areas.Procurement.Controllers
{
    [Area("Procurement")]
    [Authorize]
    [Route("Procurement/PR")]
    public class PurchaseRequestsController : Controller
    {
        private readonly IPurchaseRequestService _purchaseRequestService;
        private readonly ApplicationDbContext _db;
        private readonly IProjectDataScopeService _projectDataScopeService;
        private readonly IProjectAuthorizationService _projectAuthorizationService;
        private readonly IAuthorizationService _authorizationService;
        private readonly UserManager<User> _userManager;

        public PurchaseRequestsController(
            IPurchaseRequestService purchaseRequestService,
            ApplicationDbContext db,
            IProjectDataScopeService projectDataScopeService,
            IProjectAuthorizationService projectAuthorizationService,
            IAuthorizationService authorizationService,
            UserManager<User> userManager)
        {
            _purchaseRequestService = purchaseRequestService;
            _db = db;
            _projectDataScopeService = projectDataScopeService;
            _projectAuthorizationService = projectAuthorizationService;
            _authorizationService = authorizationService;
            _userManager = userManager;
        }

        // GET: /Procurement/PR
        [HttpGet("")]
        [HttpGet("Index")]
        [Authorize(Policy = ProjectPermissionCodes.ViewPurchaseRequests)]
        public async Task<IActionResult> Index(
            int pageIndex = 1,
            int pageSize = 20,
            int? projectId = null,
            string? status = null,
            string? keyword = null,
            CancellationToken cancellationToken = default)
        {
            var filter = new PurchaseRequestListFilterDto
            {
                PageIndex = pageIndex,
                PageSize = pageSize,
                ProjectId = projectId,
                Status = status,
                Keyword = keyword
            };

            var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);

            // 請採購單不再以專案成員或專案資料範圍作為入口權限。
            // 一般登入者固定可建立，清單至少可查看本人單據；具有採購管理權限者可查看全部。
            var dataAccess = await BuildPurchaseRequestDataAccessAsync(currentUserId);

            PagedResult<PurchaseRequestListItemDto> result =
                await _purchaseRequestService.GetListAsync(filter, currentUserId, dataAccess, cancellationToken);

            ViewBag.Filter = filter;
            ViewBag.DataAccess = dataAccess;
            ViewBag.CanCreate = await HasGlobalPermissionAsync(ProjectPermissionCodes.CreatePurchaseRequests);
            ViewBag.CreateProjectId = projectId;
            return View(result);
        }

        // GET: /Procurement/PR/Details/5
        [HttpGet("Details/{id:int}")]
        [Authorize(Policy = ProjectPermissionCodes.ViewPurchaseRequests)]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);

            var dataAccess = await BuildPurchaseRequestDataAccessAsync(currentUserId);
            var pr = await _purchaseRequestService.GetByIdAsync(id, currentUserId, dataAccess, cancellationToken);
            if (pr == null)
            {
                TempData["ErrorMessage"] = "找不到指定的採購申請單。";
                return RedirectToAction(nameof(Index));
            }

            var entityRequesterId = await _db.PurchaseRequests.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => x.RequesterId)
                .FirstOrDefaultAsync(cancellationToken);

            var isOwner = await IsCurrentRequesterAsync(entityRequesterId ?? pr.RequestedByUserId, currentUserId, cancellationToken);
            var isDraft = PurchaseRequestStatusCodes.IsDraft(pr.Status);
            var isSubmitted = PurchaseRequestStatusCodes.IsSubmitted(pr.Status);
            var isApproved = PurchaseRequestStatusCodes.IsApproved(pr.Status);
            var isRejected = PurchaseRequestStatusCodes.IsReturned(pr.Status);
            var isSystemAdministrator = await IsSystemAdministratorAsync(currentUserId, cancellationToken);
            var canEditPermission = await HasGlobalPermissionAsync(ProjectPermissionCodes.EditPurchaseRequests);
            var canDeletePermission = await HasGlobalPermissionAsync(ProjectPermissionCodes.DeletePurchaseRequests);
            var canConfirmPaperApproval = await HasGlobalPermissionAsync(ProjectPermissionCodes.ConfirmPaperApprovalPurchaseRequests);
            var canReturnPaperApproval = await HasGlobalPermissionAsync(ProjectPermissionCodes.ReturnPaperApprovalPurchaseRequests);
            var canProcessProcurement = await HasGlobalPermissionAsync(ProjectPermissionCodes.ProcessPurchaseRequests);
            var canEdit = canEditPermission && (isOwner || isSystemAdministrator) && (isDraft || isRejected);

            // 請採購資料範圍與流程操作一律由 auth.Permission / auth.RolePermission 決定；
            // SYSTEM_ADMINISTRATOR 僅保留資料庫角色層級的最高權限例外。
            ViewBag.CurrentUserId = currentUserId;
            ViewBag.IsOwner = isOwner;
            ViewBag.CanEdit = canEdit;
            ViewBag.CanConfirmPaperApproval = isSubmitted && canConfirmPaperApproval;
            ViewBag.CanReturnPaperApproval = isSubmitted && canReturnPaperApproval;
            ViewBag.CanCancel = false;
            ViewBag.CanDelete = canDeletePermission && (isOwner || isSystemAdministrator) && (isDraft || isSubmitted || isRejected);
            ViewBag.CanPrint = !isDraft && !isRejected;
            ViewBag.CanAcceptProcurement = isApproved && canProcessProcurement;
            ViewBag.IsProcurementOperator = await HasGlobalPermissionAsync(ProjectPermissionCodes.ViewSubmittedPurchaseRequests);
            ViewBag.IsSystemAdministrator = isSystemAdministrator;
            ViewBag.DataScope = dataAccess.HasGlobalAccess
                ? GTec.Application.Common.Authorization.ProjectDataScope.All
                : GTec.Application.Common.Authorization.ProjectDataScope.Own;

            // 流程資訊：退回原因與採購接手資訊直接顯示在 Details，避免使用者不知道目前由誰處理。
            var lastReturn = await (
                from log in _db.StatusLogs.AsNoTracking()
                where log.DocType == "PR" && log.DocId == id
                      && (log.NewStatus == PurchaseRequestStatusCodes.Returned || log.NewStatus == "RETURNED" || log.NewStatus == "REJECTED" || log.NewStatus == "PR_REJECTED")
                join user in _db.Users.AsNoTracking() on log.ChangedById equals user.Id into userJoin
                from user in userJoin.DefaultIfEmpty()
                join profile in _db.UserProfiles.AsNoTracking() on log.ChangedById equals profile.UserId into profileJoin
                from profile in profileJoin.DefaultIfEmpty()
                join employee in _db.Employees.AsNoTracking() on profile.EmployeeId equals employee.Id into employeeJoin
                from employee in employeeJoin.DefaultIfEmpty()
                orderby log.ChangedAt descending, log.Id descending
                select new
                {
                    log.Remark,
                    log.ChangedAt,
                    ChangedByName = employee != null ? employee.DisplayName : (profile != null ? profile.DisplayNameOverride : null) ?? (user != null ? (user.UserName ?? user.Email) : null)
                }).FirstOrDefaultAsync(cancellationToken);
            ViewBag.LastReturnReason = lastReturn?.Remark;
            ViewBag.LastReturnAt = lastReturn?.ChangedAt;
            ViewBag.LastReturnBy = lastReturn?.ChangedByName;

            var procurementCaseInfo = await (
                from pc in _db.ProcurementCases.AsNoTracking()
                where pc.PurchaseRequestId == id && pc.IsActive
                join user in _db.Users.AsNoTracking() on pc.BuyerUserId equals user.Id into userJoin
                from user in userJoin.DefaultIfEmpty()
                join profile in _db.UserProfiles.AsNoTracking() on pc.BuyerUserId equals profile.UserId into profileJoin
                from profile in profileJoin.DefaultIfEmpty()
                join employee in _db.Employees.AsNoTracking() on profile.EmployeeId equals employee.Id into employeeJoin
                from employee in employeeJoin.DefaultIfEmpty()
                orderby pc.Id descending
                select new
                {
                    pc.Id,
                    pc.ProcurementNo,
                    pc.StartedAt,
                    BuyerName = employee != null ? employee.DisplayName : (profile != null ? profile.DisplayNameOverride : null) ?? (user != null ? (user.UserName ?? user.Email) : null)
                }).FirstOrDefaultAsync(cancellationToken);
            ViewBag.ProcurementCaseId = procurementCaseInfo?.Id;
            ViewBag.ProcurementBuyerName = procurementCaseInfo?.BuyerName;
            ViewBag.ProcurementStartedAt = procurementCaseInfo?.StartedAt;
            ViewBag.ProcurementCaseNo = procurementCaseInfo?.ProcurementNo;

            // 完整流程歷程：保留每一次建立、修改、送簽、退回、重新送簽、紙本完成與採購接手。
            var workflowHistory = await (
                from log in _db.StatusLogs.AsNoTracking()
                where log.DocType == "PR" && log.DocId == id
                join user in _db.Users.AsNoTracking() on log.ChangedById equals user.Id into userJoin
                from user in userJoin.DefaultIfEmpty()
                join profile in _db.UserProfiles.AsNoTracking() on log.ChangedById equals profile.UserId into profileJoin
                from profile in profileJoin.DefaultIfEmpty()
                join employee in _db.Employees.AsNoTracking() on profile.EmployeeId equals employee.Id into employeeJoin
                from employee in employeeJoin.DefaultIfEmpty()
                orderby log.ChangedAt descending, log.Id descending
                select new PurchaseRequestHistoryItemViewModel
                {
                    Id = log.Id,
                    OldStatus = log.OldStatus,
                    NewStatus = log.NewStatus,
                    Action = log.Action,
                    StepName = log.StepName,
                    ChangedAt = log.ChangedAt,
                    Remark = log.Remark,
                    ChangedByName = !string.IsNullOrWhiteSpace(log.ChangedByName)
                        ? log.ChangedByName
                        : employee != null
                            ? employee.DisplayName
                            : profile != null && !string.IsNullOrWhiteSpace(profile.DisplayNameOverride)
                                ? profile.DisplayNameOverride
                                : user != null
                                    ? (user.UserName ?? user.Email)
                                    : null
                }).ToListAsync(cancellationToken);
            ViewBag.WorkflowHistory = workflowHistory;

            return View(pr);
        }


        // GET: /Procurement/PR/Report/5
        [HttpGet("Report/{id:int}")]
        [Authorize(Policy = ProjectPermissionCodes.ViewPurchaseRequests)]
        public async Task<IActionResult> Report(int id, bool autoPrint = false, bool finalProcurement = false, CancellationToken cancellationToken = default)
        {
            var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
            var dataAccess = await BuildPurchaseRequestDataAccessAsync(currentUserId);
            var pr = await _purchaseRequestService.GetByIdAsync(id, currentUserId, dataAccess, cancellationToken);
            if (pr == null)
            {
                TempData["ErrorMessage"] = "找不到指定的請採購單。";
                return RedirectToAction(nameof(Index));
            }

            if (PurchaseRequestStatusCodes.IsDraft(pr.Status))
            {
                TempData["ErrorMessage"] = "草稿尚未送審，無法產生正式請採購單。";
                return RedirectToAction(nameof(Details), new { id });
            }

            ViewData["AutoPrint"] = autoPrint;
            ViewData["PrintTimestamp"] = GetTaipeiNow();
            ViewData["PrintUserName"] = User.Identity?.Name ?? currentUserId;
            // 906：一般請採購單沿用第一次紙本核准狀態；完整請採購單則必須等第二次紙本核准完成後才顯示「已核准」。
            ViewData["ShowApprovedWatermark"] = !finalProcurement
                && (PurchaseRequestStatusCodes.IsApproved(pr.Status) || PurchaseRequestStatusCodes.IsProcurementStarted(pr.Status));
            ViewData["SuggestedVendors"] = await _db.PurchaseRequestSuggestedVendors.AsNoTracking()
                .Where(x => x.PurchaseRequestId == id && x.IsActive)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
                .Take(3)
                .ToListAsync(cancellationToken);
            ViewData["FinalProcurement"] = finalProcurement;
            if (finalProcurement)
            {
                var finalPurchaseOrders = await _db.PurchaseOrders.AsNoTracking()
                    .Where(x => x.PurchaseRequestId == id && x.IsActive && x.Status != PurchaseOrderStatusCodes.Cancelled)
                    .OrderBy(x => x.PONo)
                    .ToListAsync(cancellationToken);
                ViewData["FinalPurchaseOrders"] = finalPurchaseOrders;

                // 921：完整請購單列印改為「請購單 + 每張採購單」多頁列印。
                // 一張請購單可依核定供應商拆成多張 PO，因此一次帶入全部有效 PO 品項，
                // Report 會在第一頁請購單後，依 PONo 逐張產生獨立採購單頁。
                var finalPurchaseOrderIds = finalPurchaseOrders.Select(x => x.Id).ToList();
                var finalPurchaseOrderItems = await _db.PurchaseOrderItems.AsNoTracking()
                    .Where(x => finalPurchaseOrderIds.Contains(x.PurchaseOrderId) && x.IsActive)
                    .OrderBy(x => x.PurchaseOrderId)
                    .ThenBy(x => x.LineNo)
                    .ThenBy(x => x.Id)
                    .ToListAsync(cancellationToken);
                ViewData["FinalPurchaseOrderItems"] = finalPurchaseOrderItems;

                // 完整請採購單的「已核准」只代表第二次紙本核准完成。
                // 採購建議 APPROVED / ProcurementCase APPROVED 僅允許建立 PO 草稿，不能提前顯示核准浮水印。
                // PurchaseOrder.ApprovedAt 由 CompletePurchaseOrderPaperApproval 寫入，後續正式下單／到貨仍保留，
                // 因此可穩定判斷整張完整請採購單是否已完成第二次紙本核准。
                ViewData["ShowApprovedWatermark"] = finalPurchaseOrders.Count > 0
                    && finalPurchaseOrders.All(x => x.ApprovedAt.HasValue);

                // 完整請採購單「附件資料」使用最新詢價輪次的正式報價結果，
                // 不再沿用請購階段的建議廠商。每家廠商以 1 式、報價總額呈現。
                var latestInquiry = await (
                    from inquiry in _db.ProcurementInquiries.AsNoTracking()
                    join procurementCase in _db.ProcurementCases.AsNoTracking() on inquiry.ProcurementCaseId equals procurementCase.Id
                    where procurementCase.PurchaseRequestId == id
                        && procurementCase.IsActive
                        && inquiry.IsActive
                    orderby inquiry.RoundNo descending, inquiry.Id descending
                    select inquiry
                ).FirstOrDefaultAsync(cancellationToken);

                if (latestInquiry != null)
                {
                    var inquiryVendors = await _db.ProcurementInquiryVendors.AsNoTracking()
                        .Where(x => x.ProcurementInquiryId == latestInquiry.Id && x.IsActive)
                        .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
                        .ToListAsync(cancellationToken);

                    var inquiryVendorIds = inquiryVendors.Select(x => x.Id).ToList();
                    var submittedQuotations = await _db.ProcurementVendorQuotations.AsNoTracking()
                        .Where(x => inquiryVendorIds.Contains(x.ProcurementInquiryVendorId)
                            && x.IsActive
                            && x.Status == ProcurementVendorQuotationStatusCodes.Submitted)
                        .OrderBy(x => x.Id)
                        .ToListAsync(cancellationToken);

                    ViewData["FinalInquiryVendors"] = inquiryVendors;
                    ViewData["FinalSubmittedQuotations"] = submittedQuotations;

                    // 886：完整請採購單上的廠商顯示統一採用 org.Vendor.ShortName。
                    var inquiryVendorIdsForName = inquiryVendors.Select(x => x.VendorId).Distinct().ToList();
                    var vendorShortNames = await _db.Vendors.AsNoTracking()
                        .Where(x => inquiryVendorIdsForName.Contains(x.Id))
                        .Select(x => new { x.Id, x.ShortName, x.VendorName })
                        .ToDictionaryAsync(
                            x => x.Id,
                            x => string.IsNullOrWhiteSpace(x.ShortName) ? x.VendorName : x.ShortName!,
                            cancellationToken);
                    ViewData["FinalVendorShortNames"] = vendorShortNames;
                }

                var recommendation = await (
                    from r in _db.ProcurementRecommendations.AsNoTracking()
                    join c in _db.ProcurementCases.AsNoTracking() on r.ProcurementCaseId equals c.Id
                    where c.PurchaseRequestId == id && c.IsActive && r.IsActive
                    orderby r.ApprovedAt descending, r.Id descending
                    select r
                ).FirstOrDefaultAsync(cancellationToken);

                if (recommendation != null)
                {
                    ViewData["FinalRecommendation"] = recommendation;
                    var recommendationItems = await _db.ProcurementRecommendationItems.AsNoTracking()
                        .Where(x => x.ProcurementRecommendationId == recommendation.Id)
                        .OrderBy(x => x.Id)
                        .ToListAsync(cancellationToken);
                    ViewData["FinalRecommendationItems"] = recommendationItems;

                    var quotationItemIds = recommendationItems
                        .Select(x => x.ProcurementVendorQuotationItemId)
                        .Distinct()
                        .ToList();
                    ViewData["FinalQuotationItems"] = await _db.ProcurementVendorQuotationItems.AsNoTracking()
                        .Where(x => quotationItemIds.Contains(x.Id) && x.IsActive)
                        .ToListAsync(cancellationToken);
                }
            }
            return View("Report", pr);
        }

        // GET: /Procurement/PR/Create
        [HttpGet("Create")]
        [Authorize(Policy = ProjectPermissionCodes.CreatePurchaseRequests)]
        public async Task<IActionResult> Create(int? projectId, CancellationToken cancellationToken)
        {
            var model = new PurchaseRequestCreateDto
            {
                ProjectId = projectId,
                AccountingTypeCode = projectId.HasValue ? "PROJECT" : "COST_CENTER",
                AccountingSourceCode = "SELECTED",
                RequestDate = DateTime.Today
            };

            // 初始化 Items，避免 View 綁定時為 null
            if (model.Items == null)
            {
                model.Items = new List<PurchaseRequestCreateItemDto>();
            }

            // 先建立 5 筆空白明細列（不使用 LineNo，純粹提供輸入列）
            for (int i = 0; i < 5; i++)
            {
                model.Items.Add(new PurchaseRequestCreateItemDto());
            }

            await PrepareFormViewDataAsync(model, cancellationToken);
            return View(model);
        }

        // POST: /Procurement/PR/AutoCreateDraft
        // Create 頁第一次新增明細或建議廠商時，先建立表頭 DRAFT 主檔。
        [HttpPost("AutoCreateDraft")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.CreatePurchaseRequests)]
        public async Task<IActionResult> AutoCreateDraft(PurchaseRequestCreateDto model)
        {
            // 自動建檔只驗證表頭；Items / SuggestedVendors 尚未開始輸入，不列為建檔條件。
            ModelState.Remove(nameof(PurchaseRequestCreateDto.Items));
            ModelState.Remove(nameof(PurchaseRequestCreateDto.SuggestedVendors));
            await ValidatePurchaseRequestSelectionsAsync(model, HttpContext.RequestAborted);

            if (!ModelState.IsValid)
            {
                var errors = ModelState
                    .Where(x => x.Value?.Errors.Count > 0)
                    .ToDictionary(
                        x => x.Key,
                        x => x.Value!.Errors.Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "請確認此欄位。" : e.ErrorMessage).ToArray());
                return BadRequest(new { success = false, errors });
            }

            try
            {
                var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
                var pr = await _purchaseRequestService.CreateHeaderDraftAsync(model, currentUserId, HttpContext.RequestAborted);
                return Json(new
                {
                    success = true,
                    id = pr.Id,
                    requestNo = pr.PRNumber,
                    editUrl = Url.Action(nameof(Edit), new { id = pr.Id })
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new
                {
                    success = false,
                    message = ex.GetBaseException().Message
                });
            }
        }

        // POST: /Procurement/PR/Create
        [HttpPost("Create")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.CreatePurchaseRequests)]
        public async Task<IActionResult> Create(PurchaseRequestCreateDto model)
        {
            await ValidatePurchaseRequestSelectionsAsync(model, HttpContext.RequestAborted);

            // 先處理明細的有效列判斷
            var items = model.Items ?? new List<PurchaseRequestCreateItemDto>();

            // 過濾有效列：有填寫品名、有數量、或者有選取物料ID
            var validItems = items
                .Where(x =>
                    x != null &&
                    (
                        !string.IsNullOrWhiteSpace(x.Description) ||
                        (x.Quantity.HasValue && x.Quantity.Value > 0) ||
                        x.ProductSkuId.HasValue
                    ))
                .ToList();

            if (!validItems.Any())
            {
                ModelState.AddModelError(nameof(PurchaseRequestCreateDto.Items), "請至少建立一筆請採購明細。");
            }
            else
            {
                // 對有效列做欄位檢查
                for (int i = 0; i < validItems.Count; i++)
                {
                    var item = validItems[i];

                    if (string.IsNullOrWhiteSpace(item.Description))
                    {
                        ModelState.AddModelError(nameof(PurchaseRequestCreateDto.Items), $"第 {i + 1} 筆明細：請輸入品名。");
                    }

                    if (!item.Quantity.HasValue || item.Quantity.Value <= 0)
                    {
                        ModelState.AddModelError(nameof(PurchaseRequestCreateDto.Items), $"第 {i + 1} 筆明細：數量必須大於 0。");
                    }

                    if (item.UnitPrice.HasValue && item.UnitPrice.Value < 0)
                    {
                        ModelState.AddModelError(nameof(PurchaseRequestCreateDto.Items), $"第 {i + 1} 筆明細：預估單價不可小於 0。");
                    }

                    if (item.BudgetAmount.HasValue && item.BudgetAmount.Value < 0)
                    {
                        ModelState.AddModelError(nameof(PurchaseRequestCreateDto.Items), $"第 {i + 1} 筆明細：預算金額不可小於 0。");
                    }
                }
            }

            if (!ModelState.IsValid)
            {
                // 如果驗證失敗，重新補滿空白列讓使用者繼續編輯
                if (model.Items == null)
                {
                    model.Items = new List<PurchaseRequestCreateItemDto>();
                }

                if (model.Items.Count < 5)
                {
                    var lack = 5 - model.Items.Count;
                    for (int i = 0; i < lack; i++)
                    {
                        model.Items.Add(new PurchaseRequestCreateItemDto());
                    }
                }

                await PrepareFormViewDataAsync(model, HttpContext.RequestAborted);
                return View(model);
            }

            // 將過濾後的有效列塞回 model，避免把完全空白列傳入 Service
            model.Items = validItems;

            try
            {
                var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
                var pr = await _purchaseRequestService.CreateDraftAsync(model, currentUserId);

                TempData["SuccessMessage"] = "採購申請單草稿已建立。";
                return RedirectToAction("Details", new { id = pr.Id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);

                if (model.Items == null)
                {
                    model.Items = new List<PurchaseRequestCreateItemDto>();
                }

                if (model.Items.Count < 5)
                {
                    var lack = 5 - model.Items.Count;
                    for (int i = 0; i < lack; i++)
                    {
                        model.Items.Add(new PurchaseRequestCreateItemDto());
                    }
                }

                await PrepareFormViewDataAsync(model, HttpContext.RequestAborted);
                return View(model);
            }
        }

        // GET: /Procurement/PR/Edit/5
        [HttpGet("Edit/{id:int}")]
        [Authorize(Policy = ProjectPermissionCodes.EditPurchaseRequests)]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);

            var dataAccess = await BuildPurchaseRequestDataAccessAsync(currentUserId);
            var pr = await _purchaseRequestService.GetByIdAsync(id, currentUserId, dataAccess, cancellationToken);
            if (pr == null)
            {
                TempData["ErrorMessage"] = "找不到指定的採購申請單。";
                return RedirectToAction(nameof(Index));
            }

            var editableStatus = PurchaseRequestStatusCodes.IsEditableByOwner(pr.Status);
            var isOwner = await IsCurrentRequesterAsync(pr.RequestedByUserId, currentUserId, cancellationToken);
            var isSystemAdministrator = await IsSystemAdministratorAsync(currentUserId, cancellationToken);
            if (!editableStatus || (!isOwner && !isSystemAdministrator))
            {
                TempData["ErrorMessage"] = "只有填單本人可以編輯草稿或退回的請採購單；系統管理員可代為處理。";
                return RedirectToAction(nameof(Details), new { id });
            }

            // 將 DTO 轉換為編輯用的 View Model
            var model = new PurchaseRequestCreateDto
            {
                ProjectId = pr.ProjectId,
                AccountingTypeCode = pr.AccountingTypeCode,
                AccountingSourceCode = pr.AccountingSourceCode,
                AccountingDepartmentId = pr.AccountingDepartmentId,
                AccountingCode = pr.AccountingCode,
                AccountingName = pr.AccountingName,
                RequestDate = pr.RequestDate,
                RequiredDate = pr.RequiredDate,
                DeliveryLocationCode = pr.DeliveryLocationCode,
                DeliveryLocation = pr.DeliveryLocation,
                DepartmentId = pr.DepartmentId,
                RequestCategoryCode = pr.RequestCategoryCode,
                BudgetAmount = pr.BudgetAmount,
                CurrencyCode = pr.CurrencyCode,
                Priority = pr.Priority,
                Description = pr.Description,
                Remark = pr.Remark,
                SuggestedVendors = (pr.SuggestedVendors ?? Array.Empty<PurchaseRequestSuggestedVendorDto>()).Select(x => new PurchaseRequestSuggestedVendorInputDto
                {
                    Id = x.Id, VendorId = x.VendorId, VendorNameSnapshot = x.VendorNameSnapshot, VendorShortNameSnapshot = x.VendorShortNameSnapshot,
                    ContactPerson = x.ContactPerson, ContactPhone = x.ContactPhone, Quantity = x.Quantity, UnitPrice = x.UnitPrice,
                    Amount = x.Amount, Remark = x.Remark, IsPreferred = x.IsPreferred, SortOrder = x.SortOrder
                }).ToList()
            };

            // 載入既有明細
            if (pr.Items != null)
            {
                model.Items = pr.Items.Select(x => new PurchaseRequestCreateItemDto
                {
                    Id = x.Id,
                    LineNo = x.LineNo,
                    ProductSkuId = x.ProductSkuId,
                    ItemSourceCode = x.ProductSkuId.HasValue ? "EXISTING" : "MANUAL",
                    Description = x.Description,
                    Spec = x.Spec,
                    UnitId = x.UnitId,
                    Unit = x.Unit,
                    Quantity = x.Quantity,
                    BudgetAmount = x.BudgetAmount,
                    DeliveryLocationCode = x.DeliveryLocationCode,
                    DeliveryLocation = x.DeliveryLocation,
                    UnitPrice = x.UnitPrice,
                    Amount = x.Amount,
                    RequiredDate = x.RequiredDate,
                    Remark = x.Remark
                }).ToList();
            }

            // 補足空白列至 5 筆
            if (model.Items == null) model.Items = new List<PurchaseRequestCreateItemDto>();
            if (model.Items.Count < 5)
            {
                var lack = 5 - model.Items.Count;
                for (int i = 0; i < lack; i++)
                {
                    model.Items.Add(new PurchaseRequestCreateItemDto());
                }
            }

            ViewData["PRNumber"] = pr.PRNumber;
            ViewData["StatusDisplayName"] = pr.StatusDisplayName;
            await PrepareFormViewDataAsync(model, cancellationToken);

            return View(model);
        }

        // POST: /Procurement/PR/Edit/5
        [HttpPost("Edit/{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.EditPurchaseRequests)]
        public async Task<IActionResult> Edit(int id, PurchaseRequestCreateDto model)
        {
            var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
            var entity = await _db.PurchaseRequests.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, HttpContext.RequestAborted);
            if (entity == null)
            {
                TempData["ErrorMessage"] = "找不到指定的請採購單。";
                return RedirectToAction(nameof(Index));
            }

            var editableStatus = PurchaseRequestStatusCodes.IsEditableByOwner(entity.Status);
            var isOwner = await IsCurrentRequesterAsync(entity.RequesterId, currentUserId, HttpContext.RequestAborted);
            var isSystemAdministrator = await IsSystemAdministratorAsync(currentUserId, HttpContext.RequestAborted);
            if (!editableStatus || (!isOwner && !isSystemAdministrator))
            {
                TempData["ErrorMessage"] = "只有填單本人可以編輯草稿或退回的請採購單；系統管理員可代為處理。";
                return RedirectToAction(nameof(Details), new { id });
            }

            // 939：PR 編號一旦產生，費用歸屬即成為文件編號的一部分，後續 Edit 不得改變。
            // 前端雖已鎖定，但後端仍以資料庫原值覆寫，避免直接 POST 竄改造成 RequestNo 與專案／成本中心不一致。
            if (!string.IsNullOrWhiteSpace(entity.RequestNo))
            {
                model.AccountingTypeCode = entity.AccountingTypeCode;
                model.AccountingSourceCode = entity.AccountingSourceCode;
                model.AccountingDepartmentId = entity.AccountingDepartmentId;
                model.AccountingCode = entity.AccountingCode;
                model.AccountingName = entity.AccountingName;
                model.ProjectId = entity.ProjectId;

                ModelState.Remove(nameof(PurchaseRequestCreateDto.AccountingTypeCode));
                ModelState.Remove(nameof(PurchaseRequestCreateDto.AccountingSourceCode));
                ModelState.Remove(nameof(PurchaseRequestCreateDto.AccountingDepartmentId));
                ModelState.Remove(nameof(PurchaseRequestCreateDto.AccountingCode));
                ModelState.Remove(nameof(PurchaseRequestCreateDto.AccountingName));
                ModelState.Remove(nameof(PurchaseRequestCreateDto.ProjectId));
            }

            await ValidatePurchaseRequestSelectionsAsync(model, HttpContext.RequestAborted);

            // 828：明細／建議廠商已改為即時 CRUD；表頭儲存不再依賴前端隱藏陣列。
            ModelState.Remove(nameof(PurchaseRequestCreateDto.Items));
            ModelState.Remove(nameof(PurchaseRequestCreateDto.SuggestedVendors));
            model.Items = new List<PurchaseRequestCreateItemDto>();
            model.SuggestedVendors = new List<PurchaseRequestSuggestedVendorInputDto>();

            if (!ModelState.IsValid)
            {
                if (model.Items.Count < 5)
                {
                    var lack = 5 - model.Items.Count;
                    for (int i = 0; i < lack; i++) model.Items.Add(new PurchaseRequestCreateItemDto());
                }
                ViewData["PRNumber"] = entity.RequestNo;
                ViewData["StatusDisplayName"] = entity.Status;
                await PrepareFormViewDataAsync(model, HttpContext.RequestAborted);
                return View(model);
            }

            try
            {
                await _purchaseRequestService.UpdateDraftAsync(id, model, currentUserId, isSystemAdministrator);

                TempData["SuccessMessage"] = "採購申請單已更新。";
                return RedirectToAction("Details", new { id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);

                if (model.Items == null)
                {
                    model.Items = new List<PurchaseRequestCreateItemDto>();
                }

                if (model.Items.Count < 5)
                {
                    var lack = 5 - model.Items.Count;
                    for (int i = 0; i < lack; i++)
                    {
                        model.Items.Add(new PurchaseRequestCreateItemDto());
                    }
                }

                ViewData["PRNumber"] = entity.RequestNo;
                ViewData["StatusDisplayName"] = entity.Status;
                await PrepareFormViewDataAsync(model, HttpContext.RequestAborted);
                return View(model);
            }
        }


        [HttpPost("Item/Save/{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.EditPurchaseRequests)]
        public async Task<IActionResult> SaveItem(int id, int? itemId, PurchaseRequestCreateItemDto model)
        {
            var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
            var request = await _db.PurchaseRequests.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, HttpContext.RequestAborted);
            if (request == null) return NotFound(new { success = false, message = "找不到指定的請採購單。" });
            var isAdmin = await IsSystemAdministratorAsync(currentUserId, HttpContext.RequestAborted);
            var isOwner = await IsCurrentRequesterAsync(request.RequesterId, currentUserId, HttpContext.RequestAborted);
            if (!PurchaseRequestStatusCodes.IsEditableByOwner(request.Status) || (!isOwner && !isAdmin)) return Forbid();
            if (string.IsNullOrWhiteSpace(model.Description)) return BadRequest(new { success = false, message = "請輸入品名。" });
            if (!model.Quantity.HasValue || model.Quantity.Value <= 0) return BadRequest(new { success = false, message = "數量必須大於 0。" });
            if (model.UnitPrice.HasValue && model.UnitPrice.Value < 0) return BadRequest(new { success = false, message = "預估單價不可小於 0。" });
            if (!model.UnitId.HasValue || model.UnitId.Value <= 0) return BadRequest(new { success = false, message = "請選擇單位。" });
            var selectedUnit = await _db.Units.AsNoTracking().FirstOrDefaultAsync(x => x.Id == model.UnitId.Value && x.IsActive, HttpContext.RequestAborted);
            if (selectedUnit == null) return BadRequest(new { success = false, message = "所選單位不存在或已停用。" });

            await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, HttpContext.RequestAborted);
            if (model.ProductSkuId.HasValue && !await _db.SelectableProductSkus.AnyAsync(x => x.Id == model.ProductSkuId, HttpContext.RequestAborted))
                return BadRequest(new { success = false, message = "所選品項已刪除、停用或不存在。" });

            PurchaseRequestItem row;
            if (itemId.HasValue && itemId.Value > 0)
            {
                row = await _db.PurchaseRequestItems.FirstOrDefaultAsync(x => x.Id == itemId.Value && x.PurchaseRequestId == id && x.IsActive, HttpContext.RequestAborted)
                    ?? throw new KeyNotFoundException("找不到指定的請採購明細。");
                row.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                var maxLine = await _db.PurchaseRequestItems.Where(x => x.PurchaseRequestId == id && x.IsActive).MaxAsync(x => (int?)x.LineNo, HttpContext.RequestAborted) ?? 0;
                row = new PurchaseRequestItem { PurchaseRequestId = id, LineNo = maxLine + 10, IsActive = true, CreatedAt = DateTime.UtcNow };
                _db.PurchaseRequestItems.Add(row);
            }

            row.ProductSkuId = model.ProductSkuId;
            row.Description = model.Description.Trim();
            row.Spec = model.Spec;
            row.UnitId = selectedUnit.Id;
            row.Unit = selectedUnit.UnitName;
            row.Quantity = model.Quantity.Value;
            row.UnitPrice = model.UnitPrice;
            row.Amount = model.UnitPrice.HasValue ? model.UnitPrice.Value * model.Quantity.Value : null;
            row.BudgetAmount = null;
            row.RequiredDate = model.RequiredDate;
            row.DeliveryLocationCode = model.DeliveryLocationCode;
            row.DeliveryLocation = model.DeliveryLocation;
            row.Remark = model.Remark;
            await _db.SaveChangesAsync(HttpContext.RequestAborted);

            request.TotalAmount = await _db.PurchaseRequestItems.Where(x => x.PurchaseRequestId == id && x.IsActive).SumAsync(x => x.Amount ?? 0m, HttpContext.RequestAborted);
            request.UpdatedById = currentUserId;
            request.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(HttpContext.RequestAborted);

            await transaction.CommitAsync(HttpContext.RequestAborted);
            return Json(new { success = true, item = new { id = row.Id, lineNo = row.LineNo, productSkuId = row.ProductSkuId, description = row.Description, spec = row.Spec, unitId = row.UnitId, unit = row.Unit, quantity = row.Quantity, unitPrice = row.UnitPrice, amount = row.Amount, requiredDate = row.RequiredDate?.ToString("yyyy-MM-dd"), deliveryLocationCode = row.DeliveryLocationCode, deliveryLocation = row.DeliveryLocation, remark = row.Remark }, totalAmount = request.TotalAmount });
        }

        [HttpPost("Item/Delete/{id:int}/{itemId:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.EditPurchaseRequests)]
        public async Task<IActionResult> DeleteItem(int id, int itemId)
        {
            var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
            var request = await _db.PurchaseRequests.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, HttpContext.RequestAborted);
            if (request == null) return NotFound();
            var isAdmin = await IsSystemAdministratorAsync(currentUserId, HttpContext.RequestAborted);
            var isOwner = await IsCurrentRequesterAsync(request.RequesterId, currentUserId, HttpContext.RequestAborted);
            if (!PurchaseRequestStatusCodes.IsEditableByOwner(request.Status) || (!isOwner && !isAdmin)) return Forbid();
            var row = await _db.PurchaseRequestItems.FirstOrDefaultAsync(x => x.Id == itemId && x.PurchaseRequestId == id && x.IsActive, HttpContext.RequestAborted);
            if (row == null) return NotFound();
            row.IsActive = false;
            row.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
            request.TotalAmount = await _db.PurchaseRequestItems.Where(x => x.PurchaseRequestId == id && x.IsActive).SumAsync(x => x.Amount ?? 0m, HttpContext.RequestAborted);
            request.UpdatedById = currentUserId;
            request.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
            return Json(new { success = true, totalAmount = request.TotalAmount });
        }

        [HttpPost("SuggestedVendor/Save/{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.EditPurchaseRequests)]
        public async Task<IActionResult> SaveSuggestedVendor(int id, int? suggestedVendorId, PurchaseRequestSuggestedVendorInputDto model)
        {
            var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
            var request = await _db.PurchaseRequests.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, HttpContext.RequestAborted);
            if (request == null) return NotFound(new { success = false, message = "找不到指定的請採購單。" });
            var isAdmin = await IsSystemAdministratorAsync(currentUserId, HttpContext.RequestAborted);
            var isOwner = await IsCurrentRequesterAsync(request.RequesterId, currentUserId, HttpContext.RequestAborted);
            if (!PurchaseRequestStatusCodes.IsEditableByOwner(request.Status) || (!isOwner && !isAdmin)) return Forbid();
            if (!model.VendorId.HasValue || model.VendorId.Value <= 0) return BadRequest(new { success = false, message = "請選擇廠商。" });

            var duplicate = await _db.PurchaseRequestSuggestedVendors.AnyAsync(x => x.PurchaseRequestId == id && x.IsActive && x.VendorId == model.VendorId && (!suggestedVendorId.HasValue || x.Id != suggestedVendorId.Value), HttpContext.RequestAborted);
            if (duplicate) return BadRequest(new { success = false, message = "此廠商已加入。" });
            var activeCount = await _db.PurchaseRequestSuggestedVendors.CountAsync(x => x.PurchaseRequestId == id && x.IsActive, HttpContext.RequestAborted);
            if ((!suggestedVendorId.HasValue || suggestedVendorId.Value <= 0) && activeCount >= 3) return BadRequest(new { success = false, message = "建議廠商最多三筆。" });

            PurchaseRequestSuggestedVendor row;
            if (suggestedVendorId.HasValue && suggestedVendorId.Value > 0)
            {
                row = await _db.PurchaseRequestSuggestedVendors.FirstOrDefaultAsync(x => x.Id == suggestedVendorId.Value && x.PurchaseRequestId == id && x.IsActive, HttpContext.RequestAborted)
                    ?? throw new KeyNotFoundException("找不到指定的建議廠商。");
                row.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                row = new PurchaseRequestSuggestedVendor { PurchaseRequestId = id, IsActive = true, CreatedAt = DateTime.UtcNow };
                _db.PurchaseRequestSuggestedVendors.Add(row);
            }
            row.VendorId = model.VendorId;
            row.VendorNameSnapshot = model.VendorNameSnapshot ?? string.Empty;
            row.VendorShortNameSnapshot = model.VendorShortNameSnapshot;
            row.ContactPerson = model.ContactPerson;
            row.ContactPhone = model.ContactPhone;
            row.Quantity = null;
            row.UnitPrice = null;
            row.Amount = null;
            row.Remark = model.Remark;
            row.SortOrder = suggestedVendorId.HasValue && suggestedVendorId.Value > 0 ? row.SortOrder : (activeCount + 1) * 10;
            await _db.SaveChangesAsync(HttpContext.RequestAborted);

            var rows = await _db.PurchaseRequestSuggestedVendors.Where(x => x.PurchaseRequestId == id && x.IsActive).OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync(HttpContext.RequestAborted);
            for (var i = 0; i < rows.Count; i++) { rows[i].IsPreferred = i == 0; rows[i].SortOrder = (i + 1) * 10; }
            request.UpdatedById = currentUserId;
            request.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
            return Json(new { success = true, vendor = new { id = row.Id, vendorId = row.VendorId, vendorNameSnapshot = row.VendorNameSnapshot, vendorShortNameSnapshot = row.VendorShortNameSnapshot, contactPerson = row.ContactPerson, contactPhone = row.ContactPhone, remark = row.Remark, isPreferred = row.IsPreferred, sortOrder = row.SortOrder } });
        }

        [HttpPost("SuggestedVendor/Delete/{id:int}/{suggestedVendorId:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.EditPurchaseRequests)]
        public async Task<IActionResult> DeleteSuggestedVendor(int id, int suggestedVendorId)
        {
            var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
            var request = await _db.PurchaseRequests.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, HttpContext.RequestAborted);
            if (request == null) return NotFound();
            var isAdmin = await IsSystemAdministratorAsync(currentUserId, HttpContext.RequestAborted);
            var isOwner = await IsCurrentRequesterAsync(request.RequesterId, currentUserId, HttpContext.RequestAborted);
            if (!PurchaseRequestStatusCodes.IsEditableByOwner(request.Status) || (!isOwner && !isAdmin)) return Forbid();
            var row = await _db.PurchaseRequestSuggestedVendors.FirstOrDefaultAsync(x => x.Id == suggestedVendorId && x.PurchaseRequestId == id && x.IsActive, HttpContext.RequestAborted);
            if (row == null) return NotFound();
            row.IsActive = false;
            row.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
            var rows = await _db.PurchaseRequestSuggestedVendors.Where(x => x.PurchaseRequestId == id && x.IsActive).OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync(HttpContext.RequestAborted);
            for (var i = 0; i < rows.Count; i++) { rows[i].IsPreferred = i == 0; rows[i].SortOrder = (i + 1) * 10; }
            request.UpdatedById = currentUserId;
            request.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
            return Json(new { success = true });
        }

        // POST: /Procurement/PR/Submit/5
        [HttpPost("Submit/{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.EditPurchaseRequests)]
        public async Task<IActionResult> Submit(int id)
        {
            try
            {
                var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
                var isSystemAdministrator = await IsSystemAdministratorAsync(currentUserId, HttpContext.RequestAborted);
                await _purchaseRequestService.SubmitAsync(id, currentUserId, isSystemAdministrator);
                TempData["SuccessMessage"] = "請採購單已送出紙本簽核，內容已鎖定。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction("Details", new { id });
        }

        // POST: /Procurement/PR/ConfirmPaperApproval/5
        [HttpPost("ConfirmPaperApproval/{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ConfirmPaperApprovalPurchaseRequests)]
        public async Task<IActionResult> ConfirmPaperApproval(int id, string? comment)
        {
            try
            {
                var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
                await _purchaseRequestService.ConfirmPaperApprovalAsync(id, currentUserId, comment);
                TempData["SuccessMessage"] = "已確認紙本簽核完成，請採購單已進入等待採購接手。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction("Details", new { id });
        }

        // POST: /Procurement/PR/ReturnPaperApproval/5
        [HttpPost("ReturnPaperApproval/{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ReturnPaperApprovalPurchaseRequests)]
        public async Task<IActionResult> ReturnPaperApproval(int id, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                TempData["ErrorMessage"] = "退回申請人時必須填寫退回原因。";
                return RedirectToAction("Details", new { id });
            }

            reason = reason.Trim();

            try
            {
                var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
                await _purchaseRequestService.ReturnPaperApprovalAsync(id, currentUserId, reason);
                TempData["WarningMessage"] = "紙本簽核已退回申請人，申請人可修改後重新送簽。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction("Details", new { id });
        }

        // POST: /Procurement/PR/Cancel/5
        [HttpPost("Cancel/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id, string? reason)
        {
            var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
            var request = await _db.PurchaseRequests.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, HttpContext.RequestAborted);
            if (request == null)
            {
                return NotFound();
            }

            var isOwnerDraft = await IsCurrentRequesterAsync(request.RequesterId, currentUserId, HttpContext.RequestAborted) &&
                               PurchaseRequestStatusCodes.IsDraft(request.Status);
            if (!isOwnerDraft && !await HasGlobalPermissionAsync(ProjectPermissionCodes.CancelPurchaseRequests))
            {
                return Forbid();
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                reason = "作廢";
            }

            try
            {
                await _purchaseRequestService.CancelAsync(id, currentUserId, reason);
                TempData["WarningMessage"] = "採購申請單已作廢。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction("Details", new { id });
        }

        // POST: /Procurement/PR/AcceptProcurement/5
        [HttpPost("AcceptProcurement/{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessPurchaseRequests)]
        public async Task<IActionResult> AcceptProcurement(int id)
        {
            try
            {
                var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
                var result = await _purchaseRequestService.AcceptProcurementAsync(id, currentUserId, HttpContext.RequestAborted);
                TempData["SuccessMessage"] = $"已接手採購：{result.ProcurementNo}";
                return RedirectToAction("Details", "ProcurementCases", new { area = "Procurement", id = result.ProcurementCaseId });
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: /Procurement/PR/Delete/5
        [HttpPost("Delete/{id:int}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.DeletePurchaseRequests)]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            var currentUserId = await ResolveCurrentUserIdAsync(HttpContext.RequestAborted);
            var entity = await _db.PurchaseRequests.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (entity == null)
            {
                TempData["ErrorMessage"] = "找不到指定的請採購單。";
                return RedirectToAction(nameof(Index));
            }

            if (!PurchaseRequestStatusCodes.IsDraft(entity.Status) && !PurchaseRequestStatusCodes.IsSubmitted(entity.Status) && !PurchaseRequestStatusCodes.IsReturned(entity.Status))
            {
                TempData["ErrorMessage"] = "只有草稿、紙本送審中或已退回的請採購單可以刪除；紙本核准後不得刪除。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var isOwner = await IsCurrentRequesterAsync(entity.RequesterId, currentUserId, cancellationToken);
            if (!isOwner && !await IsSystemAdministratorAsync(currentUserId, cancellationToken))
            {
                TempData["ErrorMessage"] = "只有填單本人可以刪除自己的請採購單；系統管理員可代為處理。";
                return RedirectToAction(nameof(Index));
            }

            entity.IsActive = false;
            entity.UpdatedById = currentUserId;
            entity.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);

            TempData["SuccessMessage"] = "請採購單已刪除。";
            return RedirectToAction(nameof(Index));
        }

        private static bool IsSameUserId(string? left, string? right)
        {
            return !string.IsNullOrWhiteSpace(left) &&
                   !string.IsNullOrWhiteSpace(right) &&
                   string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private async Task<bool> IsCurrentRequesterAsync(
            string? requesterId,
            string? resolvedCurrentUserId,
            CancellationToken cancellationToken)
        {
            if (IsSameUserId(requesterId, resolvedCurrentUserId))
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(requesterId))
            {
                return false;
            }

            var requester = await _db.Users.AsNoTracking()
                .Where(x => x.Id == requesterId)
                .Select(x => new { x.NormalizedEmail, x.NormalizedUserName, x.Email, x.UserName })
                .FirstOrDefaultAsync(cancellationToken);

            if (requester == null)
            {
                return false;
            }

            var principalNames = User.Claims
                .Select(x => x.Value)
                .Append(User.Identity?.Name)
                .Where(x => !string.IsNullOrWhiteSpace(x) && x!.Contains('@'))
                .Select(x => x!.Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (principalNames.Length == 0)
            {
                return false;
            }

            var requesterNames = new[]
            {
                requester.NormalizedEmail,
                requester.NormalizedUserName,
                requester.Email?.Trim().ToUpperInvariant(),
                requester.UserName?.Trim().ToUpperInvariant()
            }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!)
            .Distinct(StringComparer.OrdinalIgnoreCase);

            return requesterNames.Any(x => principalNames.Contains(x, StringComparer.OrdinalIgnoreCase));
        }

        private async Task<string> ResolveCurrentUserIdAsync(CancellationToken cancellationToken)
        {
            // 外部登入時 NameIdentifier/sub 可能是外部身分識別值；先以目前登入 Email/UserName
            // 對應 AspNetUsers，避免誤採另一筆「存在但不是目前帳號」的本機 UserId。
            var loginNames = new[]
            {
                User.FindFirstValue(ClaimTypes.Email),
                User.FindFirstValue("email"),
                User.FindFirstValue("preferred_username"),
                User.Identity?.Name
            }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

            if (loginNames.Length > 0)
            {
                var matchedId = await _db.Users.AsNoTracking()
                    .Where(x => (x.NormalizedEmail != null && loginNames.Contains(x.NormalizedEmail)) ||
                                (x.NormalizedUserName != null && loginNames.Contains(x.NormalizedUserName)))
                    .Select(x => x.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (!string.IsNullOrWhiteSpace(matchedId))
                {
                    return matchedId;
                }
            }

            var candidates = new[]
            {
                _userManager.GetUserId(User),
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                User.FindFirstValue("sub")
            }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

            foreach (var candidate in candidates)
            {
                if (await _db.Users.AsNoTracking().AnyAsync(x => x.Id == candidate, cancellationToken))
                {
                    return candidate;
                }
            }

            return candidates.FirstOrDefault() ?? string.Empty;
        }

        private async Task<bool> HasGlobalPermissionAsync(string permissionCode)
        {
            return (await _authorizationService.AuthorizeAsync(User, permissionCode)).Succeeded;
        }

        private async Task<bool> IsSystemAdministratorAsync(string currentUserId, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(currentUserId))
            {
                return false;
            }

            // 最高權限仍以資料庫實際角色為準，不依賴登入 Cookie 內可能過期的 Role Claim。
            return await (
                from userRole in _db.Set<IdentityUserRole<string>>().AsNoTracking()
                join role in _db.Set<IdentityRole>().AsNoTracking()
                    on userRole.RoleId equals role.Id
                where userRole.UserId == currentUserId
                      && role.NormalizedName == "SYSTEM_ADMINISTRATOR"
                select userRole.RoleId)
                .AnyAsync(cancellationToken);
        }

        private async Task<GTec.Application.Common.Authorization.ProjectDataAccessContext> BuildPurchaseRequestDataAccessAsync(string currentUserId)
        {
            var isSystemAdministrator = await IsSystemAdministratorAsync(currentUserId, HttpContext.RequestAborted);
            var canViewSubmittedAll = await HasGlobalPermissionAsync(ProjectPermissionCodes.ViewSubmittedPurchaseRequests);
            var canViewOwn = await HasGlobalPermissionAsync(ProjectPermissionCodes.ViewOwnPurchaseRequests);

            return new GTec.Application.Common.Authorization.ProjectDataAccessContext
            {
                UserId = currentUserId,
                HasGlobalAccess = isSystemAdministrator || canViewSubmittedAll,
                CanViewOtherUsersDrafts = isSystemAdministrator,
                CanViewOwnRecords = isSystemAdministrator || canViewSubmittedAll || canViewOwn
            };
        }

        private static DateTimeOffset GetTaipeiNow()
        {
            var utcNow = DateTimeOffset.UtcNow;
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei");
                return TimeZoneInfo.ConvertTime(utcNow, tz);
            }
            catch (TimeZoneNotFoundException)
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById("Taipei Standard Time");
                return TimeZoneInfo.ConvertTime(utcNow, tz);
            }
        }

        private async Task ValidatePurchaseRequestSelectionsAsync(
            PurchaseRequestCreateDto model,
            CancellationToken cancellationToken)
        {
            if (model.DepartmentId.HasValue)
            {
                var departmentExists = await _db.Departments.AsNoTracking()
                    .AnyAsync(x => x.Id == model.DepartmentId.Value && x.IsActive, cancellationToken);
                if (!departmentExists)
                {
                    ModelState.AddModelError(nameof(model.DepartmentId), "請購單位不存在或已停用，請重新選擇。");
                }
            }

            var accountingType = model.AccountingTypeCode?.Trim().ToUpperInvariant();
            if (accountingType == "PROJECT" && model.ProjectId.HasValue)
            {
                var projectExists = await _db.Projects.AsNoTracking()
                    .AnyAsync(x => x.Id == model.ProjectId.Value, cancellationToken);
                if (!projectExists)
                {
                    ModelState.AddModelError(nameof(model.ProjectId), "費用歸屬專案不存在，請重新選擇。");
                }
            }
            else if (accountingType == "COST_CENTER" && model.AccountingDepartmentId.HasValue)
            {
                // 組織表尚未定案前，AccountingDepartmentId 暫作 cmn.CodeList(COST_CENTER).Id 的表單選取值；不寫回 prx.PurchaseRequest.AccountingDepartmentId。
                var costCenterExists = await _db.CommonCodes.AsNoTracking()
                    .AnyAsync(x =>
                        x.Id == model.AccountingDepartmentId.Value
                        && x.IsActive
                        && x.CodeType == "COST_CENTER",
                        cancellationToken);
                if (!costCenterExists)
                {
                    ModelState.AddModelError(nameof(model.AccountingDepartmentId), "成本中心不存在或已停用，請重新選擇。");
                }
            }

            if (!string.IsNullOrWhiteSpace(model.CurrencyCode))
            {
                var currencyExists = await _db.Currencies.AsNoTracking()
                    .AnyAsync(x => x.CurrencyCode == model.CurrencyCode && x.IsActive, cancellationToken);
                if (!currencyExists)
                {
                    ModelState.AddModelError(nameof(model.CurrencyCode), "幣別不存在或已停用，請重新選擇。");
                }
            }

            if (!string.IsNullOrWhiteSpace(model.DeliveryLocationCode))
            {
                var deliveryLocationExists = await _db.CommonCodes.AsNoTracking()
                    .AnyAsync(x =>
                        x.CodeType == "ASSET_LOCATION"
                        && x.Code == model.DeliveryLocationCode
                        && x.IsActive,
                        cancellationToken);
                if (!deliveryLocationExists)
                {
                    ModelState.AddModelError(nameof(model.DeliveryLocationCode), "交貨地點不存在或已停用，請重新選擇。");
                }
            }

            var suggestedVendorIds = (model.SuggestedVendors ?? new List<PurchaseRequestSuggestedVendorInputDto>())
                .Where(x => x?.VendorId is > 0)
                .Select(x => x.VendorId!.Value)
                .Distinct()
                .ToList();
            if (suggestedVendorIds.Count > 0)
            {
                var activeVendorCount = await _db.Vendors.AsNoTracking()
                    .CountAsync(x => suggestedVendorIds.Contains(x.Id) && x.IsActive, cancellationToken);
                if (activeVendorCount != suggestedVendorIds.Count)
                {
                    ModelState.AddModelError(nameof(model.SuggestedVendors), "部分建議廠商不存在或已停用，請重新選擇。");
                }
            }
        }

        private async Task PrepareFormViewDataAsync(PurchaseRequestCreateDto model, CancellationToken cancellationToken)
        {
            if (model.ProjectId.HasValue && model.ProjectId.Value > 0)
            {
                var project = await _db.Projects.AsNoTracking()
                    .Where(x => x.Id == model.ProjectId.Value)
                    .Select(x => new { x.ProjectNo, x.ProjectNameCN })
                    .FirstOrDefaultAsync(cancellationToken);
                ViewBag.ProjectDisplayName = project == null ? string.Empty : $"{project.ProjectNo} {project.ProjectNameCN}";
            }
            else
            {
                ViewBag.ProjectDisplayName = string.Empty;
            }

            if (model.DepartmentId.HasValue)
            {
                var department = await _db.Departments.AsNoTracking()
                    .Where(x => x.Id == model.DepartmentId.Value)
                    .Select(x => new { x.DepartmentCode, x.DepartmentName })
                    .FirstOrDefaultAsync(cancellationToken);
                ViewBag.DepartmentDisplayName = department == null ? string.Empty : $"{department.DepartmentCode} {department.DepartmentName}";
            }
            else
            {
                ViewBag.DepartmentDisplayName = string.Empty;
            }


            // 成本中心暫以 cmn.CodeList(CodeType=COST_CENTER) 為唯一選取來源；組織表定案後再移回 Department。
            if (string.Equals(model.AccountingTypeCode, "COST_CENTER", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(model.AccountingCode))
            {
                model.AccountingDepartmentId = await _db.CommonCodes.AsNoTracking()
                    .Where(x => x.IsActive && x.CodeType == "COST_CENTER" && x.Code == model.AccountingCode)
                    .Select(x => (int?)x.Id)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            ViewBag.CostCenterOptions = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.IsActive && x.CodeType == "COST_CENTER")
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Code)
                .Select(x => new SelectListItem(
                    $"{x.Code}｜{x.Name}",
                    x.Id.ToString(),
                    model.AccountingDepartmentId.HasValue && x.Id == model.AccountingDepartmentId.Value))
                .ToListAsync(cancellationToken);

            // 457 的 DEPARTMENT 舊值於表單載入時轉為 COST_CENTER。
            if (string.Equals(model.AccountingTypeCode, "DEPARTMENT", StringComparison.OrdinalIgnoreCase))
            {
                model.AccountingTypeCode = "COST_CENTER";
            }

            model.AccountingSourceCode = "SELECTED";

            var categoryCodes = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.IsActive && (x.CodeType == "PURCHASE_REQUEST_CATEGORY" || x.CodeGroup == "PURCHASE_REQUEST_CATEGORY"))
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Name)
                .Select(x => new SelectListItem(x.Name, x.Code, x.Code == model.RequestCategoryCode))
                .ToListAsync(cancellationToken);
            if (categoryCodes.Count == 0)
            {
                categoryCodes = new List<SelectListItem>
                {
                    new("原料", "RAW_MATERIAL", model.RequestCategoryCode == "RAW_MATERIAL"),
                    new("物料", "MATERIAL", model.RequestCategoryCode == "MATERIAL"),
                    new("設備", "EQUIPMENT", model.RequestCategoryCode == "EQUIPMENT"),
                    new("營業費用", "OPERATING_EXPENSE", model.RequestCategoryCode == "OPERATING_EXPENSE"),
                    new("製造費用", "MANUFACTURING_EXPENSE", model.RequestCategoryCode == "MANUFACTURING_EXPENSE"),
                    new("其他", "OTHER", model.RequestCategoryCode == "OTHER")
                };
            }
            ViewBag.RequestCategoryOptions = categoryCodes;

            ViewBag.CurrencyOptions = await _db.Currencies.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderByDescending(x => x.IsBaseCurrency).ThenBy(x => x.SortOrder).ThenBy(x => x.CurrencyCode)
                .Select(x => new SelectListItem($"{x.CurrencyCode}｜{x.CurrencyName}", x.CurrencyCode, x.CurrencyCode == model.CurrencyCode))
                .ToListAsync(cancellationToken);

            var priorities = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.IsActive && (x.CodeType == "PURCHASE_REQUEST_PRIORITY" || x.CodeGroup == "PURCHASE_REQUEST_PRIORITY"))
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Name)
                .Select(x => new SelectListItem(x.Name, x.Code, x.Code == model.Priority))
                .ToListAsync(cancellationToken);
            if (priorities.Count == 0)
            {
                priorities = new List<SelectListItem>
                {
                    new("一般", "一般", string.IsNullOrWhiteSpace(model.Priority) || model.Priority == "一般"),
                    new("急件", "急件", model.Priority == "急件"),
                    new("最速件", "最速件", model.Priority == "最速件")
                };
            }
            ViewBag.PriorityOptions = priorities;

            ViewBag.DeliveryLocationOptions = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.IsActive && x.CodeType == "ASSET_LOCATION")
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Name)
                .Select(x => new SelectListItem(x.Name, x.Code, x.Code == model.DeliveryLocationCode))
                .ToListAsync(cancellationToken);

        }

        // 請採購單位專用 Lookup：Drawer 顯示部門代碼／名稱，但 id 必須回傳 Department PK。
        // 不共用 Project.DepartmentLookup，因為 Project 模組以 DepartmentCode 作為 id。
        [HttpGet("DepartmentLookup")]
        public async Task<IActionResult> DepartmentLookup(string? keyword, CancellationToken cancellationToken)
        {
            var term = (keyword ?? string.Empty).Trim();
            var query = _db.Departments.AsNoTracking().Where(x => x.IsActive);

            if (!string.IsNullOrWhiteSpace(term))
            {
                query = query.Where(x =>
                    x.DepartmentCode.Contains(term) ||
                    x.DepartmentName.Contains(term) ||
                    (x.DepartmentNameEn != null && x.DepartmentNameEn.Contains(term)));
            }

            var rows = await query
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.DepartmentCode)
                .Take(term.Length == 0 ? 30 : 20)
                .Select(x => new
                {
                    id = x.Id,
                    code = x.DepartmentCode,
                    text = x.DepartmentName,
                    meta = "部門主檔｜部門代碼：" + x.DepartmentCode
                })
                .ToListAsync(cancellationToken);

            return Json(rows);
        }

        // 請採購明細單位 Auto Complete：共用 cmn.Unit 單位主檔，避免 Drawer 疊 Drawer。
        [HttpGet("UnitLookup")]
        public async Task<IActionResult> UnitLookup(string? keyword, CancellationToken cancellationToken)
        {
            var term = (keyword ?? string.Empty).Trim();
            var query = _db.Units.AsNoTracking().Where(x => x.IsActive);
            if (!string.IsNullOrWhiteSpace(term))
            {
                query = query.Where(x => x.UnitCode.Contains(term) || x.UnitName.Contains(term));
            }

            var rows = await query
                .OrderBy(x => x.UnitName)
                .ThenBy(x => x.UnitCode)
                .Take(20)
                .Select(x => new { id = x.Id, code = x.UnitCode, name = x.UnitName })
                .ToListAsync(cancellationToken);
            return Json(rows);
        }

        // === AJAX Action: 取得物料列表 (供 Modal 使用) ===
        [HttpGet("VendorLookup")]
        public async Task<IActionResult> VendorLookup(string? keyword, CancellationToken cancellationToken)
        {
            var term = (keyword ?? string.Empty).Trim();
            if (term.Length < 1)
            {
                return Json(Array.Empty<object>());
            }

            // Auto Complete 候選只取必要欄位，避免每次按鍵都 Join Contacts。
            var rows = await _db.Vendors
                .AsNoTracking()
                .Where(x => x.IsActive &&
                    ((x.VendorCode != null && x.VendorCode.StartsWith(term)) ||
                     x.VendorName.Contains(term) ||
                     (x.ShortName != null && x.ShortName.Contains(term))))
                .OrderByDescending(x => x.VendorCode != null && x.VendorCode.StartsWith(term))
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.VendorName)
                .Take(10)
                .Select(x => new
                {
                    id = x.Id,
                    code = x.VendorCode,
                    name = x.VendorName,
                    shortName = x.ShortName,
                    taxId = x.TaxIdNumber
                })
                .ToListAsync(cancellationToken);

            return Json(rows);
        }

        [HttpGet("VendorDetail/{vendorId:int}")]
        public async Task<IActionResult> VendorDetail(int vendorId, CancellationToken cancellationToken)
        {
            var row = await _db.Vendors
                .AsNoTracking()
                .Where(x => x.Id == vendorId && x.IsActive)
                .Select(x => new
                {
                    id = x.Id,
                    code = x.VendorCode,
                    name = x.VendorName,
                    shortName = x.ShortName,
                    taxId = x.TaxIdNumber,
                    phone = x.Phone,
                    contactPerson = x.Contacts
                        .Where(c => c.IsActive)
                        .OrderByDescending(c => c.IsPrimary)
                        .ThenBy(c => c.SortOrder)
                        .Select(c => c.ContactName)
                        .FirstOrDefault(),
                    contactPhone = x.Contacts
                        .Where(c => c.IsActive)
                        .OrderByDescending(c => c.IsPrimary)
                        .ThenBy(c => c.SortOrder)
                        .Select(c => c.Phone ?? c.Mobile)
                        .FirstOrDefault()
                })
                .FirstOrDefaultAsync(cancellationToken);

            return row == null ? NotFound() : Json(row);
        }

[HttpGet("GetMaterialList")]
        public async Task<IActionResult> GetMaterialList(string? keyword, int? projectId, CancellationToken cancellationToken)
        {
            // 品項搜尋不以專案成員資格限制；ProjectId 僅作費用歸屬與篩選資訊。
            keyword = keyword?.Trim();
            if (string.IsNullOrWhiteSpace(keyword) || keyword.Length < 2)
            {
                ViewBag.SearchMessage = "請輸入至少 2 個字搜尋品項。";
                return PartialView("_MaterialSearchPartial", new List<GTec.Domain.Entities.ProductSku>());
            }

            var query = _db.SelectableProductSkus
                .AsNoTracking()
                .Include(x => x.Product)
                    .ThenInclude(x => x.Media.Where(m => m.IsActive && m.MediaType == "IMAGE" && m.FileMaster.IsActive))
                .Include(x => x.BaseUnit)
                .Where(x => x.IsActive && x.Product.IsActive)
                .Where(x => x.SkuCode.Contains(keyword) ||
                            (x.SkuName != null && x.SkuName.Contains(keyword)) ||
                            x.Product.ProductCode.Contains(keyword) ||
                            x.Product.ProductName.Contains(keyword) ||
                            (x.Product.SpecificationSummary != null && x.Product.SpecificationSummary.Contains(keyword)));

            var list = await query
                .OrderBy(x => x.Product.ProductName)
                .ThenBy(x => x.SkuCode)
                .Take(20)
                .ToListAsync(cancellationToken);

            return PartialView("_MaterialSearchPartial", list);
        }
    }
}
