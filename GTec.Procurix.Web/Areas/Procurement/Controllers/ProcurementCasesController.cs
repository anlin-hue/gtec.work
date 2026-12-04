using System.Security.Claims;
using GTec.Application.Procurement.PR;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Authorization;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Infrastructure.Numbering;
using GTec.Procurix.Web.Areas.Procurement.Models;
using GTec.Procurix.Web.Models.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Procurement.Controllers
{
    [Area("Procurement")]
    [Route("Procurement/Cases")]
    [Authorize(Policy = ProjectPermissionCodes.ViewProcurementCases)]
    public class ProcurementCasesController : Controller
    {
        private const string PurchasePaymentReferenceType = "PURCHASE_PAYMENT_REQUEST";
        private const string SignedPaymentFileCategory = "SIGNED_PAYMENT_REQUEST";
        private const long MaxSignedPaymentFileSizeBytes = 20_000_000;
        private static readonly HashSet<string> AllowedSignedPaymentExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf"
        };

        private readonly ApplicationDbContext _db;
        private readonly IAuthorizationService _authorizationService;
        private readonly IFileStorageAppService _fileStorage;

        public ProcurementCasesController(ApplicationDbContext db, IAuthorizationService authorizationService, IFileStorageAppService fileStorage)
        {
            _db = db;
            _authorizationService = authorizationService;
            _fileStorage = fileStorage;
        }

        [HttpGet("")]
        [HttpGet("Index")]
        public async Task<IActionResult> Index(string? keyword, string? status, int pageIndex = 1, int pageSize = 20, CancellationToken cancellationToken = default)
        {
            pageIndex = Math.Max(1, pageIndex);
            pageSize = pageSize is 10 or 20 or 50 ? pageSize : 20;
            keyword = keyword?.Trim();
            status = status?.Trim();

            var query =
                from pc in _db.ProcurementCases.AsNoTracking()
                join pr in _db.PurchaseRequests.AsNoTracking() on pc.PurchaseRequestId equals pr.Id
                join projectJoin in _db.Projects.AsNoTracking() on pr.ProjectId equals projectJoin.Id into projects
                from project in projects.DefaultIfEmpty()
                where pc.IsActive && pr.IsActive
                select new
                {
                    pc,
                    pr,
                    ProjectNo = project != null ? project.ProjectNo : null,
                    ProjectName = project != null ? project.ProjectNameCN : null
                };

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    x.pc.ProcurementNo.Contains(keyword) ||
                    x.pr.RequestNo.Contains(keyword) ||
                    (x.ProjectNo != null && x.ProjectNo.Contains(keyword)) ||
                    (x.ProjectName != null && x.ProjectName.Contains(keyword)));
            }

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(x => x.pc.Status == status);

            var totalCount = await query.CountAsync(cancellationToken);
            var rows = await query
                .OrderByDescending(x => x.pc.StartedAt)
                .ThenByDescending(x => x.pc.Id)
                .Skip((pageIndex - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new
                {
                    x.pc.Id,
                    x.pc.ProcurementNo,
                    x.pc.PurchaseRequestId,
                    PurchaseRequestNo = x.pr.RequestNo,
                    x.pr.RequesterId,
                    x.pc.BuyerUserId,
                    x.ProjectNo,
                    x.ProjectName,
                    x.pr.TotalAmount,
                    x.pr.CurrencyCode,
                    x.pc.Status,
                    x.pc.StartedAt,
                    x.pc.ResultType
                })
                .ToListAsync(cancellationToken);

            var names = await ResolveUserDisplayNamesAsync(rows.SelectMany(x => new[] { x.RequesterId, x.BuyerUserId }), cancellationToken);
            var items = rows.Select(x => new ProcurementCaseListItemViewModel
            {
                Id = x.Id,
                ProcurementNo = x.ProcurementNo,
                PurchaseRequestId = x.PurchaseRequestId,
                PurchaseRequestNo = x.PurchaseRequestNo,
                ProjectNo = x.ProjectNo,
                ProjectName = x.ProjectName,
                RequesterName = GetName(names, x.RequesterId),
                BuyerName = GetName(names, x.BuyerUserId),
                TotalAmount = x.TotalAmount,
                CurrencyCode = x.CurrencyCode,
                Status = x.Status,
                StatusDisplayName = ProcurementCaseStatusCodes.GetDisplayName(x.Status),
                StartedAt = x.StartedAt,
                ResultType = x.ResultType,
                ResultTypeDisplayName = ProcurementResultTypes.GetDisplayName(x.ResultType)
            }).ToList();

            ViewBag.Keyword = keyword;
            ViewBag.Status = status;
            ViewBag.PageIndex = pageIndex;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalCount = totalCount;
            return View(items);
        }

        [HttpGet("Details/{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken = default)
        {
            var row = await (
                from pc in _db.ProcurementCases.AsNoTracking()
                join pr in _db.PurchaseRequests.AsNoTracking() on pc.PurchaseRequestId equals pr.Id
                join projectJoin in _db.Projects.AsNoTracking() on pr.ProjectId equals projectJoin.Id into projects
                from project in projects.DefaultIfEmpty()
                where pc.Id == id && pc.IsActive && pr.IsActive
                select new
                {
                    pc,
                    pr,
                    ProjectNo = project != null ? project.ProjectNo : null,
                    ProjectName = project != null ? project.ProjectNameCN : null
                }).FirstOrDefaultAsync(cancellationToken);

            if (row == null)
            {
                TempData["ErrorMessage"] = "找不到指定的採購案件。";
                return RedirectToAction(nameof(Index));
            }

            var names = await ResolveUserDisplayNamesAsync(new[] { row.pr.RequesterId, row.pc.BuyerUserId, row.pc.StartedByUserId }, cancellationToken);
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var canProcessPermission = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ProcessProcurementCases)).Succeeded;
            var canConvertPermission = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ConvertProcurementCaseToProjectContract)).Succeeded;
            var canManageContracts = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ManageContracts)).Succeeded;
            var isSystemAdministrator = User.IsInRole("SYSTEM_ADMINISTRATOR");
            var isBuyer = !string.IsNullOrWhiteSpace(currentUserId) && string.Equals(currentUserId, row.pc.BuyerUserId, StringComparison.OrdinalIgnoreCase);

            var model = new ProcurementCaseDetailsViewModel
            {
                Id = row.pc.Id,
                ProcurementNo = row.pc.ProcurementNo,
                PurchaseRequestId = row.pr.Id,
                PurchaseRequestNo = row.pr.RequestNo,
                ProjectId = row.pr.ProjectId,
                ProjectNo = row.ProjectNo,
                ProjectName = row.ProjectName,
                RequesterName = GetName(names, row.pr.RequesterId),
                BuyerName = GetName(names, row.pc.BuyerUserId),
                TotalAmount = row.pr.TotalAmount,
                CurrencyCode = row.pr.CurrencyCode,
                Status = row.pc.Status,
                StatusDisplayName = ProcurementCaseStatusCodes.GetDisplayName(row.pc.Status),
                StartedAt = row.pc.StartedAt,
                ResultType = row.pc.ResultType,
                ResultTypeDisplayName = ProcurementResultTypes.GetDisplayName(row.pc.ResultType),
                RequestDate = row.pr.RequestDate,
                RequiredDate = row.pr.RequiredDate,
                Priority = row.pr.Priority,
                AccountingTypeCode = row.pr.AccountingTypeCode,
                AccountingCode = row.pr.AccountingCode,
                AccountingName = row.pr.AccountingName,
                DeliveryLocation = row.pr.DeliveryLocation,
                RequestDescription = row.pr.Description,
                RequestRemark = row.pr.Remark,
                ProjectContractId = row.pc.ProjectContractId,
                CanProcess = canProcessPermission && (isBuyer || isSystemAdministrator),
                CanConvertToProjectContract = (canConvertPermission || canManageContracts || isSystemAdministrator) && row.pr.ProjectId.HasValue
            };

            model.InquiryCount = await _db.ProcurementInquiries.AsNoTracking()
                .CountAsync(x => x.ProcurementCaseId == id && x.IsActive, cancellationToken);
            var latestInquiry = await _db.ProcurementInquiries.AsNoTracking()
                .Where(x => x.ProcurementCaseId == id && x.IsActive)
                .OrderByDescending(x => x.RoundNo)
                .ThenByDescending(x => x.Id)
                .Select(x => new { x.Id, x.Status })
                .FirstOrDefaultAsync(cancellationToken);
            model.LatestInquiryId = latestInquiry?.Id;
            model.LatestInquiryStatus = latestInquiry?.Status ?? string.Empty;

            if (model.LatestInquiryId.HasValue)
            {
                var latestInquiryItemIds = await _db.ProcurementInquiryItems.AsNoTracking()
                    .Where(x => x.ProcurementInquiryId == model.LatestInquiryId.Value && x.IsActive)
                    .Select(x => x.Id)
                    .ToListAsync(cancellationToken);
                var latestRecommendationId = await _db.ProcurementRecommendations.AsNoTracking()
                    .Where(x => x.ProcurementInquiryId == model.LatestInquiryId.Value && x.IsActive)
                    .Select(x => (int?)x.Id)
                    .FirstOrDefaultAsync(cancellationToken);
                if (latestRecommendationId.HasValue && latestInquiryItemIds.Count > 0)
                {
                    var selectedInquiryItemIds = await _db.ProcurementRecommendationItems.AsNoTracking()
                        .Where(x => x.ProcurementRecommendationId == latestRecommendationId.Value)
                        .Select(x => x.ProcurementInquiryItemId)
                        .Distinct()
                        .ToListAsync(cancellationToken);
                    model.RecommendationSelectionComplete =
                        selectedInquiryItemIds.Count == latestInquiryItemIds.Count &&
                        latestInquiryItemIds.All(selectedInquiryItemIds.Contains);
                }
            }

            model.Items = await _db.PurchaseRequestItems.AsNoTracking()
                .Where(x => x.PurchaseRequestId == row.pr.Id && x.IsActive)
                .OrderBy(x => x.LineNo)
                .ThenBy(x => x.Id)
                .Select(x => new ProcurementCaseItemViewModel
                {
                    LineNo = x.LineNo,
                    Description = x.Description,
                    Spec = x.Spec,
                    Quantity = x.Quantity,
                    Unit = x.Unit,
                    UnitPrice = x.UnitPrice,
                    Amount = x.Amount,
                    RequiredDate = x.RequiredDate,
                    DeliveryLocation = x.DeliveryLocation
                })
                .ToListAsync(cancellationToken);

            var purchaseOrderRows = await _db.PurchaseOrders.AsNoTracking()
                .Where(x => x.ProcurementCaseId == id && x.IsActive)
                .OrderBy(x => x.PONo)
                .Select(x => new
                {
                    x.Id,
                    x.PONo,
                    x.VendorId,
                    x.VendorNameSnapshot,
                    x.Status,
                    x.CurrencyCode,
                    x.TotalAmount,
                    x.OrderDate,
                    x.ExpectedDate,
                    x.OrderedAt,
                    x.PartialReceivedAt,
                    x.ReceivedAt,
                    x.AcceptedAt,
                    ItemCount = _db.PurchaseOrderItems.Count(i => i.PurchaseOrderId == x.Id && i.IsActive),
                    LatestReceiptId = _db.PurchaseOrderReceipts.Where(r => r.PurchaseOrderId == x.Id).OrderByDescending(r => r.Id).Select(r => (int?)r.Id).FirstOrDefault(),
                    LatestPaymentRequestId = _db.PurchasePaymentRequests.Where(r => r.PurchaseOrderId == x.Id).OrderByDescending(r => r.Id).Select(r => (int?)r.Id).FirstOrDefault(),
                    LatestPaymentRequestStatus = _db.PurchasePaymentRequests.Where(r => r.PurchaseOrderId == x.Id).OrderByDescending(r => r.Id).Select(r => r.Status).FirstOrDefault(),
                    SourceProjectContractId = _db.ProjectContracts.Where(c => c.SourcePurchaseOrderId == x.Id && c.DeletedAt == null).Select(c => (int?)c.Id).FirstOrDefault(),
                    SourceProjectContractStatusCode = _db.ProjectContracts.Where(c => c.SourcePurchaseOrderId == x.Id && c.DeletedAt == null).Select(c => c.ContractStatusCode).FirstOrDefault(),
                    SourceProjectContractValuationCount = _db.ProjectContracts.Where(c => c.SourcePurchaseOrderId == x.Id && c.DeletedAt == null)
                        .Select(c => _db.ProjectContractValuations.Count(v => v.ProjectContractId == c.Id && v.DeletedAt == null && v.IsActive && v.ValuationStatusCode != "CANCELLED")).FirstOrDefault(),
                    SourceProjectContractPaidValuationCount = _db.ProjectContracts.Where(c => c.SourcePurchaseOrderId == x.Id && c.DeletedAt == null)
                        .Select(c => _db.ProjectContractValuations.Count(v => v.ProjectContractId == c.Id && v.DeletedAt == null && v.IsActive && v.ValuationStatusCode == "PAID")).FirstOrDefault(),
                    SourceProjectContractHasFinalPaidValuation = _db.ProjectContracts.Where(c => c.SourcePurchaseOrderId == x.Id && c.DeletedAt == null)
                        .Select(c => _db.ProjectContractValuations.Any(v => v.ProjectContractId == c.Id && v.DeletedAt == null && v.IsActive && v.IsFinalPayment && v.ValuationStatusCode == "PAID")).FirstOrDefault(),
                    SourceProjectContractHasDownstream = _db.ProjectContracts
                        .Where(c => c.SourcePurchaseOrderId == x.Id && c.DeletedAt == null)
                        .Select(c =>
                            _db.ProjectContractValuations.Any(v => v.ProjectContractId == c.Id && v.DeletedAt == null)
                            || _db.ProjectContractBillings.Any(b => b.ProjectContractId == c.Id && b.DeletedAt == null)
                            || _db.ProjectContractChanges.Any(ch => ch.ProjectContractId == c.Id && ch.DeletedAt == null))
                        .FirstOrDefault()
                })
                .ToListAsync(cancellationToken);

            var purchaseOrderIdsForReceiptHistory = purchaseOrderRows.Select(x => x.Id).ToList();
            var receiptHistoryRows = purchaseOrderIdsForReceiptHistory.Count == 0
                ? new List<PurchaseOrderReceipt>()
                : await _db.PurchaseOrderReceipts.AsNoTracking()
                    .Where(x => purchaseOrderIdsForReceiptHistory.Contains(x.PurchaseOrderId))
                    .OrderBy(x => x.CreatedAt)
                    .ThenBy(x => x.Id)
                    .ToListAsync(cancellationToken);
            var receiptHistoryIds = receiptHistoryRows.Select(x => x.Id).ToList();
            var receiptHistoryItemRows = receiptHistoryIds.Count == 0
                ? new List<ProcurementCasePurchaseOrderReceiptHistoryLineViewModel>()
                : await (
                    from receiptItem in _db.PurchaseOrderReceiptItems.AsNoTracking()
                    join orderItem in _db.PurchaseOrderItems.AsNoTracking() on receiptItem.PurchaseOrderItemId equals orderItem.Id
                    where receiptHistoryIds.Contains(receiptItem.PurchaseOrderReceiptId)
                    orderby receiptItem.PurchaseOrderReceiptId, orderItem.LineNo, orderItem.Id
                    select new ProcurementCasePurchaseOrderReceiptHistoryLineViewModel
                    {
                        ReceiptId = receiptItem.PurchaseOrderReceiptId,
                        LineNo = orderItem.LineNo,
                        Description = orderItem.Description,
                        Unit = orderItem.Unit,
                        Quantity = receiptItem.Quantity
                    })
                    .ToListAsync(cancellationToken);
            var receiptHistoryUserNames = await ResolveUserDisplayNamesAsync(receiptHistoryRows.Select(x => x.CreatedById), cancellationToken);

            model.PurchaseOrders = purchaseOrderRows.Select(x => new ProcurementCasePurchaseOrderViewModel
            {
                Id = x.Id,
                PONo = x.PONo,
                VendorId = x.VendorId,
                VendorName = x.VendorNameSnapshot ?? "-",
                Status = x.Status,
                StatusDisplayName = x.SourceProjectContractId.HasValue
                    ? (string.Equals(x.SourceProjectContractStatusCode, "COMPLETED", StringComparison.OrdinalIgnoreCase)
                        ? "合約已結案"
                        : x.SourceProjectContractValuationCount > 0 && x.SourceProjectContractValuationCount == x.SourceProjectContractPaidValuationCount && x.SourceProjectContractHasFinalPaidValuation
                            ? "估驗付款完成"
                            : x.SourceProjectContractValuationCount > 0
                                ? "估驗中"
                                : "已建立下包合約")
                    : string.Equals(x.LatestPaymentRequestStatus, PurchasePaymentRequestStatusCodes.Paid, StringComparison.OrdinalIgnoreCase)
                        ? "已付款"
                        : string.Equals(x.LatestPaymentRequestStatus, PurchasePaymentRequestStatusCodes.SentToFinance, StringComparison.OrdinalIgnoreCase)
                            ? "已送財務"
                            : string.Equals(x.LatestPaymentRequestStatus, PurchasePaymentRequestStatusCodes.PendingApproval, StringComparison.OrdinalIgnoreCase)
                                ? "請款簽核中"
                                : string.Equals(x.LatestPaymentRequestStatus, PurchasePaymentRequestStatusCodes.Draft, StringComparison.OrdinalIgnoreCase)
                                    ? "已請款"
                                    : PurchaseOrderStatusCodes.GetDisplayName(x.Status),
                CurrencyCode = x.CurrencyCode,
                TotalAmount = x.TotalAmount,
                OrderDate = x.OrderDate,
                ExpectedDate = x.ExpectedDate,
                OrderedAt = x.OrderedAt,
                PartialReceivedAt = x.PartialReceivedAt,
                ReceivedAt = x.ReceivedAt,
                AcceptedAt = x.AcceptedAt,
                ItemCount = x.ItemCount,
                CanSubmitApproval = model.CanProcess && x.Status == PurchaseOrderStatusCodes.Draft,
                CanApprove = model.CanProcess && x.Status == PurchaseOrderStatusCodes.PendingApproval,
                CanMarkOrdered = model.CanProcess && x.Status == PurchaseOrderStatusCodes.Approved && !x.SourceProjectContractId.HasValue,
                CanConvertToContract = model.CanConvertToProjectContract && x.Status == PurchaseOrderStatusCodes.Approved && !x.SourceProjectContractId.HasValue,
                ProjectContractId = x.SourceProjectContractId,
                ProjectContractStatusCode = x.SourceProjectContractStatusCode,
                CanCancelContractConversion = model.CanConvertToProjectContract
                    && x.SourceProjectContractId.HasValue
                    && !x.SourceProjectContractHasDownstream
                    && (string.Equals(x.SourceProjectContractStatusCode, "SIGNED", StringComparison.OrdinalIgnoreCase) || string.Equals(x.SourceProjectContractStatusCode, "DRAFT", StringComparison.OrdinalIgnoreCase)),
                CanReceive = model.CanProcess && (x.Status == PurchaseOrderStatusCodes.Ordered || x.Status == PurchaseOrderStatusCodes.PartialReceived),
                CanAccept = model.CanProcess && x.Status == PurchaseOrderStatusCodes.Received,
                LatestReceiptId = x.LatestReceiptId,
                LatestPaymentRequestId = x.LatestPaymentRequestId,
                LatestPaymentRequestStatus = x.LatestPaymentRequestStatus,
                CanCreatePaymentRequest = model.CanProcess && x.LatestReceiptId.HasValue && (x.Status == PurchaseOrderStatusCodes.Accepted || x.Status == PurchaseOrderStatusCodes.Completed),
                ReceiptHistory = receiptHistoryRows
                    .Where(r => r.PurchaseOrderId == x.Id)
                    .Select(r => new ProcurementCasePurchaseOrderReceiptHistoryViewModel
                    {
                        ReceiptId = r.Id,
                        ReceiptNo = r.ReceiptNo,
                        ReceiptDate = r.ReceiptDate,
                        CreatedAt = r.CreatedAt,
                        CreatedByName = GetName(receiptHistoryUserNames, r.CreatedById),
                        Remark = r.Remark,
                        Items = receiptHistoryItemRows
                            .Where(i => i.ReceiptId == r.Id)
                            .Select(i => new ProcurementCasePurchaseOrderReceiptHistoryLineViewModel
                            {
                                ReceiptId = i.ReceiptId,
                                LineNo = i.LineNo,
                                Description = i.Description,
                                Unit = i.Unit,
                                Quantity = i.Quantity
                            })
                            .ToList()
                    })
                    .ToList()
            }).ToList();

            model.CanCreatePurchaseOrders = model.CanProcess
                && row.pc.Status == ProcurementCaseStatusCodes.Approved
                && model.PurchaseOrders.Count == 0;
            var activePurchaseOrders = model.PurchaseOrders.Where(x => x.Status != PurchaseOrderStatusCodes.Cancelled).ToList();
            model.CanSubmitPurchaseOrderApproval = model.CanProcess && activePurchaseOrders.Count > 0 && activePurchaseOrders.All(x => x.Status == PurchaseOrderStatusCodes.Draft);
            model.CanCompletePurchaseOrderApproval = model.CanProcess && activePurchaseOrders.Count > 0 && activePurchaseOrders.All(x => x.Status == PurchaseOrderStatusCodes.PendingApproval);
            model.CanStartSubcontract = model.CanConvertToProjectContract
                && !row.pc.ProjectContractId.HasValue
                && row.pc.Status == ProcurementCaseStatusCodes.Approved
                && model.PurchaseOrders.Count == 0;
            model.CanLinkSubcontract = model.CanConvertToProjectContract
                && row.pr.ProjectId.HasValue
                && row.pc.Status == ProcurementCaseStatusCodes.Contracting
                && !row.pc.ProjectContractId.HasValue;
            if (model.CanLinkSubcontract && row.pr.ProjectId.HasValue)
            {
                model.SubcontractOptions = await _db.ProjectContracts.AsNoTracking()
                    .Where(x => x.ProjectId == row.pr.ProjectId.Value && x.IsActive && x.ContractTypeCode == "SUBCONTRACT")
                    .OrderByDescending(x => x.CreatedAt)
                    .Select(x => new ProcurementCaseSubcontractOptionViewModel { Id = x.Id, ContractNo = x.ContractNo, ContractName = x.ContractName })
                    .ToListAsync(cancellationToken);
            }
            var activePurchaseOrderIds = model.PurchaseOrders
                .Where(x => x.Status != PurchaseOrderStatusCodes.Cancelled)
                .Select(x => x.Id)
                .ToList();
            var activePoCount = activePurchaseOrderIds.Count;
            var paymentRequestedPurchaseOrderIds = activePoCount == 0
                ? new List<int>()
                : await _db.PurchasePaymentRequests.AsNoTracking()
                    .Where(x => activePurchaseOrderIds.Contains(x.PurchaseOrderId))
                    .Select(x => x.PurchaseOrderId)
                    .Distinct()
                    .ToListAsync(cancellationToken);
            var paymentSentToFinancePurchaseOrderIds = activePoCount == 0
                ? new List<int>()
                : await _db.PurchasePaymentRequests.AsNoTracking()
                    .Where(x => activePurchaseOrderIds.Contains(x.PurchaseOrderId)
                        && (x.Status == PurchasePaymentRequestStatusCodes.SentToFinance || x.Status == PurchasePaymentRequestStatusCodes.Paid))
                    .Select(x => x.PurchaseOrderId)
                    .Distinct()
                    .ToListAsync(cancellationToken);
            var paymentPaidPurchaseOrderIds = activePoCount == 0
                ? new List<int>()
                : await _db.PurchasePaymentRequests.AsNoTracking()
                    .Where(x => activePurchaseOrderIds.Contains(x.PurchaseOrderId)
                        && x.Status == PurchasePaymentRequestStatusCodes.Paid)
                    .Select(x => x.PurchaseOrderId)
                    .Distinct()
                    .ToListAsync(cancellationToken);
            var generalPurchaseOrderIds = model.PurchaseOrders
                .Where(x => x.Status != PurchaseOrderStatusCodes.Cancelled && !x.ProjectContractId.HasValue)
                .Select(x => x.Id)
                .ToList();
            model.ActivePurchaseOrderCount = activePoCount;
            model.PaymentApplicablePurchaseOrderCount = generalPurchaseOrderIds.Count;
            model.PaymentRequestedPurchaseOrderCount = paymentRequestedPurchaseOrderIds.Count(id => generalPurchaseOrderIds.Contains(id));
            model.PaymentSentToFinancePurchaseOrderCount = paymentSentToFinancePurchaseOrderIds.Count(id => generalPurchaseOrderIds.Contains(id));
            model.PaymentPaidPurchaseOrderCount = paymentPaidPurchaseOrderIds.Count(id => generalPurchaseOrderIds.Contains(id));

            if (row.pc.ProjectContractId.HasValue)
            {
                var contractSnapshot = await _db.ProjectContracts.AsNoTracking()
                    .Where(x => x.Id == row.pc.ProjectContractId.Value && x.IsActive)
                    .Select(x => new { x.ContractStatusCode })
                    .FirstOrDefaultAsync(cancellationToken);
                model.ProjectContractStatusCode = contractSnapshot?.ContractStatusCode;
                model.HasSubcontractValuation = await _db.ProjectContractValuations.AsNoTracking()
                    .AnyAsync(x => x.ProjectContractId == row.pc.ProjectContractId.Value && x.IsActive, cancellationToken);
                model.CanCreateSubcontractValuation = model.CanProcess
                    && string.Equals(row.pc.ResultType, ProcurementResultTypes.Subcontract, StringComparison.OrdinalIgnoreCase)
                    && contractSnapshot != null
                    && !string.Equals(contractSnapshot.ContractStatusCode, "DRAFT", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(contractSnapshot.ContractStatusCode, "CANCELLED", StringComparison.OrdinalIgnoreCase);
            }

            var allPurchaseOrdersReady = activePoCount > 0 && model.PurchaseOrders
                .Where(x => x.Status != PurchaseOrderStatusCodes.Cancelled)
                .All(x => x.ProjectContractId.HasValue
                    ? string.Equals(x.ProjectContractStatusCode, "COMPLETED", StringComparison.OrdinalIgnoreCase)
                    : (x.Status == PurchaseOrderStatusCodes.Accepted || x.Status == PurchaseOrderStatusCodes.Completed)
                        && paymentPaidPurchaseOrderIds.Contains(x.Id));
            var subcontractValuationReady = activePoCount == 0
                && string.Equals(row.pc.ResultType, ProcurementResultTypes.Subcontract, StringComparison.OrdinalIgnoreCase)
                && row.pc.ProjectContractId.HasValue
                && model.HasSubcontractValuation
                && string.Equals(model.ProjectContractStatusCode, "COMPLETED", StringComparison.OrdinalIgnoreCase);
            model.CanCompleteCase = model.CanProcess
                && row.pc.Status != ProcurementCaseStatusCodes.Completed
                && (allPurchaseOrdersReady || subcontractValuationReady);

            var historyRows = await _db.StatusLogs.AsNoTracking()
                .Where(x => x.DocType == "PROCUREMENT_CASE" && x.DocId == id)
                .OrderByDescending(x => x.ChangedAt)
                .ThenByDescending(x => x.Id)
                .ToListAsync(cancellationToken);
            var historyNames = await ResolveUserDisplayNamesAsync(historyRows.Select(x => x.ChangedById), cancellationToken);
            model.History = historyRows.Select(x => new ProcurementCaseHistoryItemViewModel
            {
                Id = x.Id,
                OldStatus = x.OldStatus,
                NewStatus = x.NewStatus,
                Action = x.Action,
                StepName = x.StepName,
                ChangedByName = !string.IsNullOrWhiteSpace(x.ChangedByName) ? x.ChangedByName : GetName(historyNames, x.ChangedById),
                ChangedAt = x.ChangedAt,
                Remark = x.Remark
            }).ToList();

            return View(model);
        }


        [HttpPost("{id:int}/create-purchase-orders")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> CreatePurchaseOrders(int id, CancellationToken cancellationToken = default)
        {
            var procurementCase = await _db.ProcurementCases
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (procurementCase == null) return NotFound();

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var isSystemAdministrator = User.IsInRole("SYSTEM_ADMINISTRATOR");
            var isBuyer = !string.IsNullOrWhiteSpace(currentUserId)
                && string.Equals(currentUserId, procurementCase.BuyerUserId, StringComparison.OrdinalIgnoreCase);
            if (!isBuyer && !isSystemAdministrator) return Forbid();

            if (procurementCase.Status != ProcurementCaseStatusCodes.Approved)
            {
                TempData["ErrorMessage"] = "採購案件尚未完成核定，無法建立正式採購單。";
                return RedirectToAction(nameof(Details), new { id });
            }

            if (await _db.PurchaseOrders.AnyAsync(x => x.ProcurementCaseId == id && x.IsActive, cancellationToken))
            {
                TempData["ErrorMessage"] = "此採購案件已建立正式採購單，請勿重複轉單。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var caseRecommendation = await _db.ProcurementCaseRecommendations
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.ProcurementCaseId == id && x.IsActive && x.Status == ProcurementRecommendationStatusCodes.Approved, cancellationToken);
            if (caseRecommendation == null)
            {
                TempData["ErrorMessage"] = "找不到已核定的案件級採購建議，無法建立正式採購單。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var sourceCandidates = await (
                from ri in _db.ProcurementRecommendationItems.AsNoTracking()
                join r in _db.ProcurementRecommendations.AsNoTracking() on ri.ProcurementRecommendationId equals r.Id
                join iv in _db.ProcurementInquiryVendors.AsNoTracking() on ri.ProcurementInquiryVendorId equals iv.Id
                join qi in _db.ProcurementInquiryItems.AsNoTracking() on ri.ProcurementInquiryItemId equals qi.Id
                join inquiry in _db.ProcurementInquiries.AsNoTracking() on qi.ProcurementInquiryId equals inquiry.Id
                join q in _db.ProcurementVendorQuotations.AsNoTracking() on ri.ProcurementVendorQuotationId equals q.Id
                join qitem in _db.ProcurementVendorQuotationItems.AsNoTracking() on ri.ProcurementVendorQuotationItemId equals qitem.Id
                where r.ProcurementCaseId == id
                      && r.IsActive
                      && qi.IsActive
                      && inquiry.IsActive
                      && (inquiry.Status == ProcurementInquiryStatusCodes.ComparisonCompleted || inquiry.Status == ProcurementInquiryStatusCodes.Closed)
                select new { ri, r, iv, qi, inquiry, q, qitem }
            ).ToListAsync(cancellationToken);

            // 採購結果允許同一請購品項拆分給多家廠商；所有已完成輪次的核定分配都必須轉入 PO。
            var sourceRows = sourceCandidates
                .OrderBy(x => x.qi.LineNo)
                .ThenBy(x => x.inquiry.RoundNo)
                .ThenBy(x => x.ri.Id)
                .ToList();

            if (sourceRows.Count == 0)
            {
                TempData["ErrorMessage"] = "案件級採購建議沒有可轉單的核定品項。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var purchaseRequest = await _db.PurchaseRequests.AsNoTracking()
                .FirstAsync(x => x.Id == procurementCase.PurchaseRequestId, cancellationToken);
            var now = DateTime.UtcNow;
            var localDate = now.AddHours(8);

            await using var transaction = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
            try
            {
                var requestItemIds = sourceRows.Select(x => x.qi.PurchaseRequestItemId).Distinct().ToArray();
                var invalidSku = await _db.PurchaseRequestItems.AnyAsync(item => requestItemIds.Contains(item.Id)
                    && item.ProductSkuId.HasValue && !_db.SelectableProductSkus.Any(s => s.Id == item.ProductSkuId), cancellationToken);
                if (invalidSku)
                {
                    TempData["ErrorMessage"] = "採購來源含已刪除、停用或不存在的品項。";
                    return RedirectToAction(nameof(Details), new { id });
                }
                var prefix = $"PO-{localDate:yyMMdd}-";
                var existingNos = await _db.PurchaseOrders.AsNoTracking()
                    .Where(x => x.PONo.StartsWith(prefix))
                    .Select(x => x.PONo)
                    .ToListAsync(cancellationToken);
                var nextSequence = existingNos
                    .Select(x => x.Length > prefix.Length && int.TryParse(x.Substring(prefix.Length), out var n) ? n : 0)
                    .DefaultIfEmpty(0)
                    .Max() + 1;

                var createdOrders = new List<PurchaseOrder>();
                foreach (var vendorGroup in sourceRows.GroupBy(x => x.iv.VendorId))
                {
                    var first = vendorGroup.First();
                    var expectedDates = vendorGroup
                        .Select(x => x.qitem.ExpectedDeliveryDate ?? x.q.ExpectedDeliveryDate)
                        .Where(x => x.HasValue)
                        .Select(x => x!.Value)
                        .ToList();
                    DateTime? expectedDate = expectedDates.Count == 0 ? null : expectedDates.Max();
                    var po = new PurchaseOrder
                    {
                        PONo = $"{prefix}{nextSequence:000}",
                        ProjectId = purchaseRequest.ProjectId,
                        PurchaseRequestId = purchaseRequest.Id,
                        ProcurementCaseId = procurementCase.Id,
                        ProcurementRecommendationId = vendorGroup.Select(x => x.r.Id).Distinct().Count() == 1 ? vendorGroup.First().r.Id : null,
                        VendorId = first.iv.VendorId,
                        VendorCodeSnapshot = first.iv.VendorCodeSnapshot,
                        VendorNameSnapshot = first.iv.VendorNameSnapshot,
                        ContactPersonSnapshot = first.iv.ContactPersonSnapshot,
                        ContactPhoneSnapshot = first.iv.ContactPhoneSnapshot,
                        ContactEmailSnapshot = first.iv.ContactEmailSnapshot,
                        OrderDate = now,
                        ExpectedDate = expectedDate,
                        Status = PurchaseOrderStatusCodes.Draft,
                        CurrencyCode = caseRecommendation.CurrencyCode,
                        TotalAmount = vendorGroup.Sum(x => x.ri.RecommendedAmount),
                        PaymentTerms = first.q.PaymentTermText ?? first.q.PaymentTermCode,
                        ShippingTerms = first.q.DeliveryTermText ?? first.q.DeliveryTermCode,
                        DeliveryPlace = vendorGroup.Select(x => x.qi.DeliveryLocationSnapshot).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? purchaseRequest.DeliveryLocation,
                        Remark = $"由採購案件 {procurementCase.ProcurementNo} 核定結果自動建立。",
                        IsActive = true,
                        CreatedById = currentUserId,
                        CreatedAt = now
                    };
                    _db.PurchaseOrders.Add(po);
                    await _db.SaveChangesAsync(cancellationToken);

                    var lineNo = 1;
                    foreach (var source in vendorGroup.OrderBy(x => x.qi.LineNo).ThenBy(x => x.ri.Id))
                    {
                        _db.PurchaseOrderItems.Add(new PurchaseOrderItem
                        {
                            PurchaseOrderId = po.Id,
                            LineNo = lineNo++,
                            PurchaseRequestItemId = source.qi.PurchaseRequestItemId,
                            ProcurementRecommendationItemId = source.ri.Id,
                            ProcurementVendorQuotationId = source.q.Id,
                            ProcurementVendorQuotationItemId = source.qitem.Id,
                            Description = source.ri.DescriptionSnapshot,
                            Spec = source.ri.SpecSnapshot,
                            BrandModel = source.qitem.BrandModel,
                            Unit = source.ri.UnitSnapshot,
                            Quantity = source.ri.Quantity,
                            UnitPrice = source.ri.RecommendedUnitPrice,
                            Amount = source.ri.RecommendedAmount,
                            ExpectedDate = source.qitem.ExpectedDeliveryDate ?? source.q.ExpectedDeliveryDate,
                            Remark = source.ri.ItemReason,
                            IsActive = true,
                            CreatedAt = now
                        });
                    }
                    createdOrders.Add(po);
                    nextSequence++;
                }

                var oldStatus = procurementCase.Status;
                procurementCase.Status = ProcurementCaseStatusCodes.Ordered;
                procurementCase.ResultType = ProcurementResultTypes.PurchaseOrder;
                procurementCase.UpdatedById = currentUserId;
                procurementCase.UpdatedAt = now;
                _db.StatusLogs.Add(new StatusLog
                {
                    DocType = "PROCUREMENT_CASE",
                    DocId = procurementCase.Id,
                    OldStatus = oldStatus,
                    NewStatus = procurementCase.Status,
                    Action = "CreatePurchaseOrders",
                    StepName = "PO / 合約",
                    ChangedById = currentUserId,
                    ChangedAt = now,
                    Remark = $"依核定選商結果建立 {createdOrders.Count} 張採購單：{string.Join("、", createdOrders.Select(x => x.PONo))}。"
                });

                await _db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                TempData["SuccessMessage"] = $"已依廠商自動建立 {createdOrders.Count} 張採購單。";
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }

            return RedirectToAction(nameof(Details), new { id });
        }


        [HttpPost("{id:int}/purchase-orders/submit-paper-approval")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> SubmitPurchaseOrderPaperApproval(int id, CancellationToken cancellationToken = default)
        {
            var procurementCase = await _db.ProcurementCases.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (procurementCase == null) return NotFound();
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            if (!string.Equals(userId, procurementCase.BuyerUserId, StringComparison.OrdinalIgnoreCase) && !User.IsInRole("SYSTEM_ADMINISTRATOR")) return Forbid();
            var orders = await _db.PurchaseOrders.Where(x => x.ProcurementCaseId == id && x.IsActive && x.Status != PurchaseOrderStatusCodes.Cancelled).ToListAsync(cancellationToken);
            if (orders.Count == 0 || orders.Any(x => x.Status != PurchaseOrderStatusCodes.Draft))
            {
                TempData["ErrorMessage"] = "只有全部為草稿的正式採購單才能送紙本核准。";
                return RedirectToAction(nameof(Details), new { id });
            }
            var now = DateTime.UtcNow;
            foreach (var po in orders)
            {
                po.Status = PurchaseOrderStatusCodes.PendingApproval;
                po.ApprovalSubmittedAt = now; po.ApprovalSubmittedById = userId; po.UpdatedAt = now; po.UpdatedById = userId;
                await AddPurchaseOrderLogAsync(po, "SubmitPaperApproval", "請採購單紙本核准", userId, now, "完整請採購單已列印並送紙本核准。", cancellationToken, PurchaseOrderStatusCodes.Draft);
            }
            AddCaseLog(procurementCase, procurementCase.Status, procurementCase.Status, "SubmitPurchaseOrderPaperApproval", "請採購單紙本核准", userId, now, "正式採購單草稿已送紙本核准。核准完成前不得正式下單。");
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = "已送紙本核准。";
            return Redirect($"/Procurement/Cases/Details/{id}#purchase-orders");
        }

        [HttpPost("{id:int}/purchase-orders/complete-paper-approval")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> CompletePurchaseOrderPaperApproval(int id, CancellationToken cancellationToken = default)
        {
            var procurementCase = await _db.ProcurementCases.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (procurementCase == null) return NotFound();
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            if (!string.Equals(userId, procurementCase.BuyerUserId, StringComparison.OrdinalIgnoreCase) && !User.IsInRole("SYSTEM_ADMINISTRATOR")) return Forbid();
            var orders = await _db.PurchaseOrders.Where(x => x.ProcurementCaseId == id && x.IsActive && x.Status != PurchaseOrderStatusCodes.Cancelled).ToListAsync(cancellationToken);
            if (orders.Count == 0 || orders.Any(x => x.Status != PurchaseOrderStatusCodes.PendingApproval))
            {
                TempData["ErrorMessage"] = "只有待紙本核准的正式採購單才能確認核准完成。";
                return RedirectToAction(nameof(Details), new { id });
            }
            var now = DateTime.UtcNow;
            foreach (var po in orders)
            {
                po.Status = PurchaseOrderStatusCodes.Approved;
                po.ApprovedAt = now; po.ApprovedById = userId; po.UpdatedAt = now; po.UpdatedById = userId;
                await AddPurchaseOrderLogAsync(po, "CompletePaperApproval", "請採購單紙本核准", userId, now, "完整請採購單紙本核准完成，可轉合約或正式下單。", cancellationToken, PurchaseOrderStatusCodes.PendingApproval);
            }
            AddCaseLog(procurementCase, procurementCase.Status, procurementCase.Status, "CompletePurchaseOrderPaperApproval", "請採購單紙本核准", userId, now, "完整請採購單紙本核准完成，可進入合約／正式下單階段。");
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = "紙本核准完成，可轉合約或正式下單。";
            return Redirect($"/Procurement/Cases/Details/{id}#purchase-orders");
        }

        [HttpPost("{id:int}/purchase-orders/{purchaseOrderId:int}/mark-ordered")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> MarkPurchaseOrderOrdered(int id, int purchaseOrderId, CancellationToken cancellationToken = default)
        {
            var tuple = await LoadProcessableCaseAndOrderAsync(id, purchaseOrderId, cancellationToken);
            if (tuple == null) return NotFound();
            var (procurementCase, po, currentUserId) = tuple.Value;
            if (po.Status != PurchaseOrderStatusCodes.Approved)
            {
                TempData["ErrorMessage"] = "採購單必須完成紙本核准且尚未正式下單，才能執行正式下單。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var hasActiveSourceContract = await _db.ProjectContracts.AsNoTracking()
                .AnyAsync(x => x.SourcePurchaseOrderId == po.Id && x.DeletedAt == null, cancellationToken);
            if (hasActiveSourceContract)
            {
                TempData["ErrorMessage"] = "此採購單已進入下包合約流程；請先取消下包合約草稿轉換後，再執行正式下單。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var now = DateTime.UtcNow;
            var oldPoStatus = po.Status;
            po.Status = PurchaseOrderStatusCodes.Ordered;
            po.OrderedAt = now;
            po.OrderedById = currentUserId;
            po.UpdatedAt = now;
            po.UpdatedById = currentUserId;
            await AddPurchaseOrderLogAsync(po, "MarkOrdered", "正式下單", currentUserId, now, "採購單已正式下單。", cancellationToken, oldPoStatus);

            var allOrders = await _db.PurchaseOrders.Where(x => x.ProcurementCaseId == id && x.IsActive && x.Id != po.Id).ToListAsync(cancellationToken);
            if (allOrders.All(x => x.Status == PurchaseOrderStatusCodes.Ordered || x.Status == PurchaseOrderStatusCodes.PartialReceived || x.Status == PurchaseOrderStatusCodes.Received || x.Status == PurchaseOrderStatusCodes.Accepted || x.Status == PurchaseOrderStatusCodes.Completed))
            {
                var pr = await _db.PurchaseRequests.FirstAsync(x => x.Id == procurementCase.PurchaseRequestId, cancellationToken);
                var oldPrStatus = pr.Status;
                pr.Status = PurchaseRequestStatusCodes.Ordered;
                pr.UpdatedAt = now;
                pr.UpdatedById = currentUserId;
                if (!string.Equals(oldPrStatus, pr.Status, StringComparison.OrdinalIgnoreCase))
                {
                    _db.StatusLogs.Add(new StatusLog
                    {
                        DocType = "PURCHASE_REQUEST", DocId = pr.Id, OldStatus = oldPrStatus, NewStatus = pr.Status,
                        Action = "PurchaseOrdersOrdered", StepName = "已下單", ChangedById = currentUserId, ChangedAt = now,
                        Remark = $"採購案件 {procurementCase.ProcurementNo} 的正式採購單已完成下單。"
                    });
                }
            }
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = $"{po.PONo} 已標記為已下單。";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpGet("{id:int}/purchase-orders/{purchaseOrderId:int}/receipt")]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> ReceivePurchaseOrder(int id, int purchaseOrderId, CancellationToken cancellationToken = default)
        {
            var tuple = await LoadProcessableCaseAndOrderAsync(id, purchaseOrderId, cancellationToken);
            if (tuple == null) return NotFound();
            var (_, po, _) = tuple.Value;
            if (po.Status != PurchaseOrderStatusCodes.Ordered && po.Status != PurchaseOrderStatusCodes.PartialReceived)
            {
                TempData["ErrorMessage"] = "只有已下單或部分到貨的採購單可以登錄到貨。";
                return RedirectToAction(nameof(Details), new { id });
            }
            var itemRows = await _db.PurchaseOrderItems.AsNoTracking()
                .Where(x => x.PurchaseOrderId == po.Id && x.IsActive)
                .OrderBy(x => x.LineNo)
                .Select(x => new PurchaseOrderReceiptItemInputViewModel
                {
                    PurchaseOrderItemId = x.Id,
                    LineNo = x.LineNo,
                    Description = x.Description,
                    Spec = x.Spec,
                    Unit = x.Unit,
                    OrderedQuantity = x.Quantity,
                    CurrentReceivedQuantity = x.ReceivedQuantity,
                    RemainingQuantity = x.Quantity - x.ReceivedQuantity,
                    ThisReceiptQuantity = 0m
                }).ToListAsync(cancellationToken);

            var receiptHistoryRows = await (
                from receipt in _db.PurchaseOrderReceipts.AsNoTracking()
                join receiptItem in _db.PurchaseOrderReceiptItems.AsNoTracking() on receipt.Id equals receiptItem.PurchaseOrderReceiptId
                join orderItem in _db.PurchaseOrderItems.AsNoTracking() on receiptItem.PurchaseOrderItemId equals orderItem.Id
                where receipt.PurchaseOrderId == po.Id
                orderby receipt.ReceiptDate descending, receipt.Id descending, orderItem.LineNo
                select new
                {
                    Receipt = receipt,
                    Item = orderItem,
                    Quantity = receiptItem.Quantity
                }).ToListAsync(cancellationToken);

            var receiptUserNames = await ResolveUserDisplayNamesAsync(receiptHistoryRows.Select(x => x.Receipt.CreatedById), cancellationToken);
            var model = new PurchaseOrderReceiptUpdateViewModel
            {
                ProcurementCaseId = id,
                PurchaseOrderId = po.Id,
                PONo = po.PONo,
                VendorName = po.VendorNameSnapshot ?? "-",
                ReceiptDate = DateTime.Today,
                Items = itemRows,
                ReceiptHistory = receiptHistoryRows.Select(x => new PurchaseOrderReceiptHistoryItemViewModel
                {
                    ReceiptId = x.Receipt.Id,
                    ReceiptNo = x.Receipt.ReceiptNo,
                    ReceiptDate = x.Receipt.ReceiptDate,
                    LineNo = x.Item.LineNo,
                    Description = x.Item.Description,
                    Unit = x.Item.Unit,
                    Quantity = x.Quantity,
                    CreatedByName = GetName(receiptUserNames, x.Receipt.CreatedById),
                    Remark = x.Receipt.Remark
                }).ToList()
            };
            return View(model);
        }

        [HttpPost("{id:int}/purchase-orders/{purchaseOrderId:int}/receipt")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> ReceivePurchaseOrder(int id, int purchaseOrderId, PurchaseOrderReceiptUpdateViewModel model, CancellationToken cancellationToken = default)
        {
            var tuple = await LoadProcessableCaseAndOrderAsync(id, purchaseOrderId, cancellationToken);
            if (tuple == null) return NotFound();
            var (procurementCase, po, currentUserId) = tuple.Value;
            if (po.Status != PurchaseOrderStatusCodes.Ordered && po.Status != PurchaseOrderStatusCodes.PartialReceived)
            {
                TempData["ErrorMessage"] = "目前狀態不可登錄到貨。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var items = await _db.PurchaseOrderItems.Where(x => x.PurchaseOrderId == po.Id && x.IsActive).OrderBy(x => x.LineNo).ToListAsync(cancellationToken);
            var inputs = model.Items.ToDictionary(x => x.PurchaseOrderItemId, x => x.ThisReceiptQuantity);
            var receiptDeltas = new Dictionary<int, decimal>();
            foreach (var item in items)
            {
                if (!inputs.TryGetValue(item.Id, out var thisReceiptQty)) thisReceiptQty = 0m;
                var remainingQty = item.Quantity - item.ReceivedQuantity;
                if (thisReceiptQty < 0 || thisReceiptQty > remainingQty)
                {
                    TempData["ErrorMessage"] = $"第 {item.LineNo} 項本次到貨數量不得小於 0，且不得超過剩餘數量 {remainingQty:N2}。";
                    return RedirectToAction(nameof(ReceivePurchaseOrder), new { id, purchaseOrderId });
                }
                receiptDeltas[item.Id] = thisReceiptQty;
                item.ReceivedQuantity += thisReceiptQty;
                item.UpdatedAt = DateTime.UtcNow;
            }

            var receivedThisTime = receiptDeltas.Where(x => x.Value > 0).ToList();
            var allReceived = items.Count > 0 && items.All(x => x.ReceivedQuantity >= x.Quantity);
            if (receivedThisTime.Count == 0)
            {
                TempData["ErrorMessage"] = "請至少輸入一項本次到貨數量。";
                return RedirectToAction(nameof(ReceivePurchaseOrder), new { id, purchaseOrderId });
            }

            var now = DateTime.UtcNow;
            var localNow = now.AddHours(8);
            var receiptPrefix = $"RCV-{localNow:yyMMdd}-";
            var receiptNos = await _db.PurchaseOrderReceipts.AsNoTracking().Where(x => x.ReceiptNo.StartsWith(receiptPrefix)).Select(x => x.ReceiptNo).ToListAsync(cancellationToken);
            var receiptSequence = receiptNos.Select(x => x.Length > receiptPrefix.Length && int.TryParse(x.Substring(receiptPrefix.Length), out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
            var receipt = new PurchaseOrderReceipt
            {
                ReceiptNo = $"{receiptPrefix}{receiptSequence:000}",
                PurchaseOrderId = po.Id,
                ReceiptDate = model.ReceiptDate.Date,
                Remark = model.Remark?.Trim(),
                CreatedById = currentUserId,
                CreatedAt = now
            };
            _db.PurchaseOrderReceipts.Add(receipt);
            await _db.SaveChangesAsync(cancellationToken);
            foreach (var delta in receivedThisTime)
                _db.PurchaseOrderReceiptItems.Add(new PurchaseOrderReceiptItem { PurchaseOrderReceiptId = receipt.Id, PurchaseOrderItemId = delta.Key, Quantity = delta.Value });

            var oldStatus = po.Status;
            po.Status = allReceived ? PurchaseOrderStatusCodes.Received : PurchaseOrderStatusCodes.PartialReceived;
            po.PartialReceivedAt ??= now;
            po.ReceivedById = currentUserId;
            if (allReceived) po.ReceivedAt = now;
            po.UpdatedAt = now;
            po.UpdatedById = currentUserId;
            var receiptRemark = allReceived ? "所有品項已全部到貨。" : "已更新部分到貨數量。";
            if (!string.IsNullOrWhiteSpace(model.Remark)) receiptRemark += $" 備註：{model.Remark.Trim()}";
            await AddPurchaseOrderLogAsync(po, allReceived ? "ReceiveAll" : "ReceivePartial", "到貨", currentUserId, now,
                receiptRemark, cancellationToken, oldStatus);

            var caseOldStatus = procurementCase.Status;
            procurementCase.Status = ProcurementCaseStatusCodes.Receiving;
            procurementCase.UpdatedAt = now;
            procurementCase.UpdatedById = currentUserId;
            if (caseOldStatus != procurementCase.Status)
                AddCaseLog(procurementCase, caseOldStatus, procurementCase.Status, "Receiving", "到貨驗收", currentUserId, now, $"{po.PONo} 已登錄{(allReceived ? "全部" : "部分")}到貨。");

            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = $"{po.PONo} 已登錄到貨，已建立到貨單 {receipt.ReceiptNo}。";
            return Redirect($"/Procurement/Cases/Details/{id}#purchase-orders");
        }

        [HttpGet("{id:int}/receipts/{receiptId:int}/report")]
        public async Task<IActionResult> ReceiptReport(int id, int receiptId, bool autoPrint = false, CancellationToken cancellationToken = default)
        {
            var receipt = await _db.PurchaseOrderReceipts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == receiptId, cancellationToken);
            if (receipt == null) return NotFound();
            var po = await _db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == receipt.PurchaseOrderId && x.ProcurementCaseId == id && x.IsActive, cancellationToken);
            if (po == null) return NotFound();
            var model = new PurchaseOrderReceiptReportViewModel
            {
                ProcurementCaseId = id, ReceiptId = receipt.Id, ReceiptNo = receipt.ReceiptNo, PONo = po.PONo, VendorName = po.VendorNameSnapshot ?? "-", ReceiptDate = receipt.ReceiptDate, Remark = receipt.Remark, CurrencyCode = po.CurrencyCode,
                Items = await (from ri in _db.PurchaseOrderReceiptItems.AsNoTracking() join pi in _db.PurchaseOrderItems.AsNoTracking() on ri.PurchaseOrderItemId equals pi.Id where ri.PurchaseOrderReceiptId == receipt.Id orderby pi.LineNo select new PurchaseOrderReceiptReportItemViewModel { LineNo = pi.LineNo, Description = pi.Description, Spec = pi.Spec, Unit = pi.Unit, Quantity = ri.Quantity, UnitPrice = pi.UnitPrice, Amount = ri.Quantity * pi.UnitPrice }).ToListAsync(cancellationToken)
            };
            ViewData["AutoPrint"] = autoPrint;
            return View(model);
        }

        [HttpPost("{id:int}/receipts/{receiptId:int}/payment-request")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> CreatePaymentRequest(int id, int receiptId, CancellationToken cancellationToken = default)
        {
            var receipt = await _db.PurchaseOrderReceipts.FirstOrDefaultAsync(x => x.Id == receiptId, cancellationToken);
            if (receipt == null) return NotFound();
            var po = await _db.PurchaseOrders.FirstOrDefaultAsync(x => x.Id == receipt.PurchaseOrderId && x.ProcurementCaseId == id && x.IsActive, cancellationToken);
            if (po == null) return NotFound();
            if (po.Status != PurchaseOrderStatusCodes.Accepted && po.Status != PurchaseOrderStatusCodes.Completed)
            {
                TempData["ErrorMessage"] = "採購單必須完成到貨驗收後才能建立請款單。";
                return Redirect($"/Procurement/Cases/Details/{id}#purchase-orders");
            }
            var existing = await _db.PurchasePaymentRequests.AsNoTracking().FirstOrDefaultAsync(x => x.PurchaseOrderId == po.Id, cancellationToken);
            if (existing != null) return RedirectToAction(nameof(PaymentRequestDetails), new { id, paymentRequestId = existing.Id });
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var now = DateTime.UtcNow; var localNow = now.AddHours(8);
            var requestNo = await DailyDocumentNumberGenerator.NextAsync(_db, "PAY", "PAY", localNow, cancellationToken);
            var amount = await _db.PurchaseOrderItems
                .Where(x => x.PurchaseOrderId == po.Id && x.IsActive)
                .SumAsync(x => x.AcceptedQuantity * x.UnitPrice, cancellationToken);
            var request = new PurchasePaymentRequest { RequestNo = requestNo, PurchaseOrderId = po.Id, PurchaseOrderReceiptId = receipt.Id, RequestDate = localNow.Date, CurrencyCode = po.CurrencyCode, Amount = amount, Status = PurchasePaymentRequestStatusCodes.Draft, Remark = $"{po.PONo} 驗收完成後建立；最近到貨單 {receipt.ReceiptNo}。", CreatedById = userId, CreatedAt = now };
            _db.PurchasePaymentRequests.Add(request); await _db.SaveChangesAsync(cancellationToken);
            await AddPurchaseOrderLogAsync(po, "CreatePaymentRequest", "請款", userId, now, $"依到貨單 {receipt.ReceiptNo} 建立請款單 {request.RequestNo}，金額 {po.CurrencyCode} {amount:N0}。", cancellationToken, po.Status);
            await _db.SaveChangesAsync(cancellationToken);
            return RedirectToAction(nameof(PaymentRequestDetails), new { id, paymentRequestId = request.Id });
        }

        [HttpGet("{id:int}/payment-requests/{paymentRequestId:int}")]
        public async Task<IActionResult> PaymentRequestDetails(int id, int paymentRequestId, CancellationToken cancellationToken = default)
        {
            var request = await _db.PurchasePaymentRequests.AsNoTracking().FirstOrDefaultAsync(x => x.Id == paymentRequestId, cancellationToken);
            if (request == null) return NotFound();
            var po = await _db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.PurchaseOrderId && x.ProcurementCaseId == id && x.IsActive, cancellationToken);
            if (po == null || !request.PurchaseOrderReceiptId.HasValue) return NotFound();

            var receipt = await _db.PurchaseOrderReceipts.AsNoTracking().FirstAsync(x => x.Id == request.PurchaseOrderReceiptId.Value, cancellationToken);
            var paymentContext = await (
                from pr in _db.PurchaseRequests.AsNoTracking()
                join projectJoin in _db.Projects.AsNoTracking() on pr.ProjectId equals projectJoin.Id into projects
                from project in projects.DefaultIfEmpty()
                where po.PurchaseRequestId.HasValue && pr.Id == po.PurchaseRequestId.Value
                select new
                {
                    ProjectNo = project != null ? project.ProjectNo : null,
                    AccountingCode = pr.AccountingCode
                }).FirstOrDefaultAsync(cancellationToken);
            var departmentProjectText = !string.IsNullOrWhiteSpace(paymentContext?.ProjectNo)
                ? paymentContext.ProjectNo
                : paymentContext?.AccountingCode;
            var canMarkPaid = string.Equals(request.Status, PurchasePaymentRequestStatusCodes.SentToFinance, StringComparison.OrdinalIgnoreCase)
                && (User.IsInRole("FINANCE") || User.IsInRole("SYSTEM_ADMINISTRATOR"));
            var model = new PurchasePaymentRequestReportViewModel
            {
                ProcurementCaseId = id, PaymentRequestId = request.Id, RequestNo = request.RequestNo, RequestDate = request.RequestDate,
                PONo = po.PONo, ReceiptNo = receipt.ReceiptNo, VendorName = po.VendorNameSnapshot ?? "-", CurrencyCode = request.CurrencyCode,
                Amount = request.Amount, Remark = request.Remark, DepartmentProjectText = departmentProjectText, PaymentTarget = po.VendorNameSnapshot, PaymentTerms = po.PaymentTerms, Status = request.Status,
                StatusDisplayName = PurchasePaymentRequestStatusCodes.GetDisplayName(request.Status),
                CanSubmitPaperApproval = string.Equals(request.Status, PurchasePaymentRequestStatusCodes.Draft, StringComparison.OrdinalIgnoreCase),
                CanMarkSentToFinance = string.Equals(request.Status, PurchasePaymentRequestStatusCodes.PendingApproval, StringComparison.OrdinalIgnoreCase),
                CanMarkPaid = canMarkPaid,
                Items = await _db.PurchaseOrderItems.AsNoTracking()
                    .Where(pi => pi.PurchaseOrderId == po.Id && pi.IsActive)
                    .OrderBy(pi => pi.LineNo)
                    .Select(pi => new PurchaseOrderReceiptReportItemViewModel { LineNo = pi.LineNo, Description = pi.Description, Spec = pi.Spec, Unit = pi.Unit, Quantity = pi.AcceptedQuantity, UnitPrice = pi.UnitPrice, Amount = pi.AcceptedQuantity * pi.UnitPrice })
                    .ToListAsync(cancellationToken)
            };

            var paymentLogs = await _db.StatusLogs.AsNoTracking()
                .Where(x => x.DocType == "PURCHASE_ORDER" && x.DocId == po.Id && x.Remark != null && x.Remark.Contains(request.RequestNo))
                .OrderByDescending(x => x.ChangedAt)
                .ToListAsync(cancellationToken);
            var userNames = await ResolveUserDisplayNamesAsync(paymentLogs.Select(x => x.ChangedById), cancellationToken);
            model.History = paymentLogs.Select(x => new ProcurementCaseHistoryItemViewModel
            {
                Id = x.Id,
                OldStatus = x.OldStatus,
                NewStatus = x.NewStatus,
                Action = x.Action,
                StepName = x.StepName,
                ChangedByName = !string.IsNullOrWhiteSpace(x.ChangedById) && userNames.TryGetValue(x.ChangedById, out var displayName) ? displayName : x.ChangedById,
                ChangedAt = x.ChangedAt,
                Remark = x.Remark
            }).ToList();

            return View(model);
        }

        [HttpGet("{id:int}/payment-requests/{paymentRequestId:int}/report")]
        public async Task<IActionResult> PaymentRequestReport(int id, int paymentRequestId, bool autoPrint = false, CancellationToken cancellationToken = default)
        {
            var request = await _db.PurchasePaymentRequests.AsNoTracking().FirstOrDefaultAsync(x => x.Id == paymentRequestId, cancellationToken);
            if (request == null) return NotFound();
            var po = await _db.PurchaseOrders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.PurchaseOrderId && x.ProcurementCaseId == id && x.IsActive, cancellationToken);
            if (po == null || !request.PurchaseOrderReceiptId.HasValue) return NotFound();

            if (string.Equals(request.Status, PurchasePaymentRequestStatusCodes.Paid, StringComparison.OrdinalIgnoreCase))
            {
                var signedFile = await _db.FileMasters.AsNoTracking()
                    .Where(x => x.IsActive && x.DeletedAt == null
                        && x.ModuleCode == "PROCUREMENT"
                        && x.ReferenceType == PurchasePaymentReferenceType
                        && x.ReferenceId == request.Id.ToString()
                        && x.FileCategory == SignedPaymentFileCategory)
                    .OrderByDescending(x => x.CreatedAt)
                    .ThenByDescending(x => x.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (signedFile != null)
                {
                    var downloaded = await _fileStorage.DownloadAsync(
                        signedFile.ObjectName,
                        User.FindFirstValue(ClaimTypes.NameIdentifier),
                        HttpContext.Connection.RemoteIpAddress?.ToString(),
                        Request.Headers.UserAgent.ToString(),
                        cancellationToken);
                    return File(downloaded.Content.ToArray(), downloaded.ContentType, downloaded.FileName);
                }
            }

            var receipt = await _db.PurchaseOrderReceipts.AsNoTracking().FirstAsync(x => x.Id == request.PurchaseOrderReceiptId.Value, cancellationToken);
            var paymentContext = await (
                from pr in _db.PurchaseRequests.AsNoTracking()
                join projectJoin in _db.Projects.AsNoTracking() on pr.ProjectId equals projectJoin.Id into projects
                from project in projects.DefaultIfEmpty()
                where po.PurchaseRequestId.HasValue && pr.Id == po.PurchaseRequestId.Value
                select new
                {
                    ProjectNo = project != null ? project.ProjectNo : null,
                    AccountingCode = pr.AccountingCode
                }).FirstOrDefaultAsync(cancellationToken);
            var departmentProjectText = !string.IsNullOrWhiteSpace(paymentContext?.ProjectNo)
                ? paymentContext.ProjectNo
                : paymentContext?.AccountingCode;
            var model = new PaymentRequestReportViewModel
            {
                RequestNo = request.RequestNo, RequestDate = request.RequestDate, PONo = po.PONo, ReceiptNo = receipt.ReceiptNo, VendorName = po.VendorNameSnapshot ?? "-", CurrencyCode = request.CurrencyCode, Amount = request.Amount, Remark = request.Remark, DepartmentProjectText = departmentProjectText, PaymentTarget = po.VendorNameSnapshot, PaymentTerms = po.PaymentTerms,
                Status = request.Status, StatusDisplayName = PurchasePaymentRequestStatusCodes.GetDisplayName(request.Status), PaidAt = request.PaidAt,
                Items = await _db.PurchaseOrderItems.AsNoTracking()
                    .Where(pi => pi.PurchaseOrderId == po.Id && pi.IsActive)
                    .OrderBy(pi => pi.LineNo)
                    .Select(pi => new PaymentRequestReportItemViewModel { LineNo = pi.LineNo, Description = pi.Description, Spec = pi.Spec, Unit = pi.Unit, Quantity = pi.AcceptedQuantity, UnitPrice = pi.UnitPrice, Amount = pi.AcceptedQuantity * pi.UnitPrice })
                    .ToListAsync(cancellationToken)
            };
            ViewData["AutoPrint"] = autoPrint;
            return View(model);
        }

        [HttpPost("{id:int}/payment-requests/{paymentRequestId:int}/submit-paper-approval")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> SubmitPaymentRequestPaperApproval(int id, int paymentRequestId, CancellationToken cancellationToken = default)
        {
            var request = await _db.PurchasePaymentRequests.FirstOrDefaultAsync(x => x.Id == paymentRequestId, cancellationToken);
            if (request == null) return NotFound();
            var po = await _db.PurchaseOrders.FirstOrDefaultAsync(x => x.Id == request.PurchaseOrderId && x.ProcurementCaseId == id && x.IsActive, cancellationToken);
            if (po == null) return NotFound();
            if (!string.Equals(request.Status, PurchasePaymentRequestStatusCodes.Draft, StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "只有草稿請款單可以送紙本簽核。";
                return RedirectToAction(nameof(PaymentRequestDetails), new { id, paymentRequestId });
            }
            request.Status = PurchasePaymentRequestStatusCodes.PendingApproval;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var now = DateTime.UtcNow;
            await AddPurchaseOrderLogAsync(po, "SubmitPaymentRequestPaperApproval", "請款", userId, now, $"請款單 {request.RequestNo} 已送紙本簽核。", cancellationToken, po.Status);
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = $"請款單 {request.RequestNo} 已送紙本簽核。";
            return RedirectToAction(nameof(PaymentRequestDetails), new { id, paymentRequestId });
        }

        [HttpPost("{id:int}/payment-requests/{paymentRequestId:int}/mark-sent-to-finance")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> MarkPaymentRequestSentToFinance(int id, int paymentRequestId, CancellationToken cancellationToken = default)
        {
            var request = await _db.PurchasePaymentRequests.FirstOrDefaultAsync(x => x.Id == paymentRequestId, cancellationToken);
            if (request == null) return NotFound();
            var po = await _db.PurchaseOrders.FirstOrDefaultAsync(x => x.Id == request.PurchaseOrderId && x.ProcurementCaseId == id && x.IsActive, cancellationToken);
            if (po == null) return NotFound();
            if (!string.Equals(request.Status, PurchasePaymentRequestStatusCodes.PendingApproval, StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "請款單必須先送紙本簽核，才能確認簽核完成並送財務。";
                return RedirectToAction(nameof(PaymentRequestDetails), new { id, paymentRequestId });
            }
            request.Status = PurchasePaymentRequestStatusCodes.SentToFinance;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var now = DateTime.UtcNow;
            await AddPurchaseOrderLogAsync(po, "MarkPaymentRequestSentToFinance", "請款", userId, now, $"請款單 {request.RequestNo} 紙本簽核完成並已送財務；Procurix 採購端請款流程完成。", cancellationToken, po.Status);
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = $"請款單 {request.RequestNo} 已確認簽核完成並送財務。";
            return RedirectToAction(nameof(PaymentRequestDetails), new { id, paymentRequestId });
        }

        [HttpPost("{id:int}/payment-requests/{paymentRequestId:int}/mark-paid")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> MarkPaymentRequestPaid(int id, int paymentRequestId, DateTime? paidDate, IFormFile? signedPaymentFile, CancellationToken cancellationToken = default)
        {
            if (!User.IsInRole("FINANCE") && !User.IsInRole("SYSTEM_ADMINISTRATOR")) return Forbid();
            var request = await _db.PurchasePaymentRequests.FirstOrDefaultAsync(x => x.Id == paymentRequestId, cancellationToken);
            if (request == null) return NotFound();
            var po = await _db.PurchaseOrders.FirstOrDefaultAsync(x => x.Id == request.PurchaseOrderId && x.ProcurementCaseId == id && x.IsActive, cancellationToken);
            if (po == null) return NotFound();
            if (!string.Equals(request.Status, PurchasePaymentRequestStatusCodes.SentToFinance, StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "只有已完成簽核並送財務的請款單，才能登錄財務已付款。";
                return RedirectToAction(nameof(PaymentRequestDetails), new { id, paymentRequestId });
            }

            if (!paidDate.HasValue)
            {
                TempData["ErrorMessage"] = "請填寫實際付款日期。";
                return RedirectToAction(nameof(PaymentRequestDetails), new { id, paymentRequestId });
            }
            var normalizedPaidDate = paidDate.Value.Date;

            string? uploadedObjectName = null;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            if (signedPaymentFile is { Length: > 0 })
            {
                var extension = Path.GetExtension(signedPaymentFile.FileName);
                if (!AllowedSignedPaymentExtensions.Contains(extension))
                {
                    TempData["ErrorMessage"] = "已簽核影本僅支援 PDF。";
                    return RedirectToAction(nameof(PaymentRequestDetails), new { id, paymentRequestId });
                }
                if (!string.Equals(signedPaymentFile.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
                {
                    TempData["ErrorMessage"] = "已簽核影本僅支援 PDF 格式。";
                    return RedirectToAction(nameof(PaymentRequestDetails), new { id, paymentRequestId });
                }
                if (signedPaymentFile.Length > MaxSignedPaymentFileSizeBytes)
                {
                    TempData["ErrorMessage"] = "已簽核影本檔案不可超過 20 MB。";
                    return RedirectToAction(nameof(PaymentRequestDetails), new { id, paymentRequestId });
                }

                await using var stream = signedPaymentFile.OpenReadStream();
                var pdfHeader = new byte[5];
                var headerRead = await stream.ReadAsync(pdfHeader.AsMemory(0, 5), cancellationToken);
                if (headerRead < 5 || System.Text.Encoding.ASCII.GetString(pdfHeader) != "%PDF-")
                {
                    TempData["ErrorMessage"] = "檔案內容不是有效的 PDF。";
                    return RedirectToAction(nameof(PaymentRequestDetails), new { id, paymentRequestId });
                }
                stream.Position = 0;
                var uploaded = await _fileStorage.UploadAsync(new FileUploadRequestDto
                {
                    Content = stream,
                    OriginalFileName = signedPaymentFile.FileName,
                    DisplayName = $"{request.RequestNo}_已簽核影本{extension.ToLowerInvariant()}",
                    ContentType = signedPaymentFile.ContentType,
                    FileSizeBytes = signedPaymentFile.Length,
                    Prefix = "procurement/payment-requests/signed/",
                    ModuleCode = "PROCUREMENT",
                    ReferenceType = PurchasePaymentReferenceType,
                    ReferenceId = request.Id.ToString(),
                    FileCategory = SignedPaymentFileCategory,
                    Description = $"採購請款單 {request.RequestNo} 財務付款時上傳之已簽核影本",
                    AccessScope = "INTERNAL",
                    IsPublic = false,
                    IsDownloadable = true,
                    UserId = userId
                }, cancellationToken);
                uploadedObjectName = uploaded.ObjectName;
            }

            try
            {
                request.Status = PurchasePaymentRequestStatusCodes.Paid;
                request.PaidAt = normalizedPaidDate;
                var now = DateTime.UtcNow;
                var attachmentText = uploadedObjectName == null
                    ? "未上傳已簽核影本，後續列印使用系統請款單並加註已付款浮水印。"
                    : "已上傳已簽核影本，後續查看／列印直接使用該檔案。";
                await AddPurchaseOrderLogAsync(po, "MarkPaymentRequestPaid", "付款", userId, now, $"請款單 {request.RequestNo} 已由財務確認付款完成（付款日期：{normalizedPaidDate:yyyy/MM/dd}），金額 {request.CurrencyCode} {request.Amount:N0}；{attachmentText}", cancellationToken, po.Status);
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                if (!string.IsNullOrWhiteSpace(uploadedObjectName))
                {
                    try { await _fileStorage.DeleteAsync(uploadedObjectName, userId, CancellationToken.None); } catch { }
                }
                throw;
            }

            TempData["SuccessMessage"] = uploadedObjectName == null
                ? $"請款單 {request.RequestNo} 已標記為財務已付款；未上傳影本，列印將使用已付款浮水印版。"
                : $"請款單 {request.RequestNo} 已標記為財務已付款；已簽核影本已保存，後續列印將直接下載該檔案。";
            return RedirectToAction(nameof(PaymentRequestDetails), new { id, paymentRequestId });
        }

        [HttpPost("{id:int}/purchase-orders/{purchaseOrderId:int}/accept")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> AcceptPurchaseOrder(int id, int purchaseOrderId, CancellationToken cancellationToken = default)
        {
            var tuple = await LoadProcessableCaseAndOrderAsync(id, purchaseOrderId, cancellationToken);
            if (tuple == null) return NotFound();
            var (procurementCase, po, currentUserId) = tuple.Value;
            if (po.Status != PurchaseOrderStatusCodes.Received)
            {
                TempData["ErrorMessage"] = "採購單必須全部到貨後才能完成驗收。";
                return RedirectToAction(nameof(Details), new { id });
            }
            var now = DateTime.UtcNow;
            var items = await _db.PurchaseOrderItems.Where(x => x.PurchaseOrderId == po.Id && x.IsActive).ToListAsync(cancellationToken);
            foreach (var item in items)
            {
                item.AcceptedQuantity = item.Quantity;
                item.UpdatedAt = now;
            }
            var oldStatus = po.Status;
            po.Status = PurchaseOrderStatusCodes.Accepted;
            po.AcceptedAt = now;
            po.AcceptedById = currentUserId;
            po.UpdatedAt = now;
            po.UpdatedById = currentUserId;
            await AddPurchaseOrderLogAsync(po, "Accept", "驗收完成", currentUserId, now, "採購單全部品項驗收完成。", cancellationToken, oldStatus);

            var otherOrders = await _db.PurchaseOrders.AsNoTracking().Where(x => x.ProcurementCaseId == id && x.IsActive && x.Id != po.Id && x.Status != PurchaseOrderStatusCodes.Cancelled).ToListAsync(cancellationToken);
            if (otherOrders.All(x => x.Status == PurchaseOrderStatusCodes.Accepted || x.Status == PurchaseOrderStatusCodes.Completed))
            {
                var caseOldStatus = procurementCase.Status;
                procurementCase.Status = ProcurementCaseStatusCodes.Accepted;
                procurementCase.UpdatedAt = now;
                procurementCase.UpdatedById = currentUserId;
                AddCaseLog(procurementCase, caseOldStatus, procurementCase.Status, "Accepted", "到貨驗收", currentUserId, now, "所有採購單皆已完成驗收，可進入請款階段；完成請款後才能結案。");
            }
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = $"{po.PONo} 驗收完成。";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost("{id:int}/start-subcontract")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartSubcontract(int id, CancellationToken cancellationToken = default)
        {
            var procurementCase = await _db.ProcurementCases.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (procurementCase == null) return NotFound();
            var pr = await _db.PurchaseRequests.AsNoTracking().FirstAsync(x => x.Id == procurementCase.PurchaseRequestId, cancellationToken);
            if (!pr.ProjectId.HasValue) return BadRequest();
            var authorized = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ConvertProcurementCaseToProjectContract)).Succeeded
                || (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ManageContracts)).Succeeded
                || User.IsInRole("SYSTEM_ADMINISTRATOR");
            if (!authorized) return Forbid();
            var existingOrders = await _db.PurchaseOrders.Where(x => x.ProcurementCaseId == id && x.IsActive && x.Status != PurchaseOrderStatusCodes.Cancelled).ToListAsync(cancellationToken);
            var canStartBeforePo = procurementCase.Status == ProcurementCaseStatusCodes.Approved && existingOrders.Count == 0;
            if (!canStartBeforePo)
            {
                TempData["ErrorMessage"] = existingOrders.Count > 0
                    ? "採購單已建立；請至「採購單總覽」逐張 PO 轉為下包合約。"
                    : "目前案件狀態不可直接建立下包合約。";
                return RedirectToAction(nameof(Details), new { id });
            }
            var now = DateTime.UtcNow;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var oldStatus = procurementCase.Status;
            procurementCase.ResultType = ProcurementResultTypes.Subcontract;
            procurementCase.Status = ProcurementCaseStatusCodes.Contracting;
            procurementCase.UpdatedAt = now;
            procurementCase.UpdatedById = userId;
            AddCaseLog(procurementCase, oldStatus, procurementCase.Status, "StartSubcontract", "PO / 合約", userId, now, "採購核定結果改由專案下包合約承接。建立合約後請回到本案件關聯正式合約。");
            await _db.SaveChangesAsync(cancellationToken);
            return RedirectToAction("Create", "ProjectContracts", new { area = "Project", projectId = pr.ProjectId.Value, contractTypeCode = "SUBCONTRACT" });
        }

        [HttpPost("{id:int}/link-subcontract")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LinkSubcontract(int id, int projectContractId, CancellationToken cancellationToken = default)
        {
            var procurementCase = await _db.ProcurementCases.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (procurementCase == null) return NotFound();
            var pr = await _db.PurchaseRequests.AsNoTracking().FirstAsync(x => x.Id == procurementCase.PurchaseRequestId, cancellationToken);
            var authorized = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ConvertProcurementCaseToProjectContract)).Succeeded
                || (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ManageContracts)).Succeeded
                || User.IsInRole("SYSTEM_ADMINISTRATOR");
            if (!authorized) return Forbid();
            var contract = await _db.ProjectContracts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == projectContractId && x.IsActive, cancellationToken);
            if (contract == null || !pr.ProjectId.HasValue || contract.ProjectId != pr.ProjectId.Value || !string.Equals(contract.ContractTypeCode, "SUBCONTRACT", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "指定的合約不是此專案有效的下包合約。";
                return RedirectToAction(nameof(Details), new { id });
            }
            var now = DateTime.UtcNow;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            procurementCase.ProjectContractId = contract.Id;
            procurementCase.ResultType = ProcurementResultTypes.Subcontract;
            procurementCase.Status = ProcurementCaseStatusCodes.Contracting;
            procurementCase.UpdatedAt = now;
            procurementCase.UpdatedById = userId;
            AddCaseLog(procurementCase, ProcurementCaseStatusCodes.Contracting, ProcurementCaseStatusCodes.Contracting, "LinkSubcontract", "PO / 合約", userId, now, $"已關聯下包合約 {contract.ContractNo}。合約流程完成後可正式下單。");
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = $"已關聯下包合約 {contract.ContractNo}。";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost("{id:int}/complete")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> CompleteCase(int id, CancellationToken cancellationToken = default)
        {
            var procurementCase = await _db.ProcurementCases.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (procurementCase == null) return NotFound();
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var isBuyer = string.Equals(userId, procurementCase.BuyerUserId, StringComparison.OrdinalIgnoreCase);
            if (!isBuyer && !User.IsInRole("SYSTEM_ADMINISTRATOR")) return Forbid();

            var orders = await _db.PurchaseOrders.Where(x => x.ProcurementCaseId == id && x.IsActive && x.Status != PurchaseOrderStatusCodes.Cancelled).ToListAsync(cancellationToken);
            var orderIds = orders.Select(o => o.Id).ToList();
            var paymentPoIds = await _db.PurchasePaymentRequests.AsNoTracking()
                .Where(x => orderIds.Contains(x.PurchaseOrderId)
                    && x.Status == PurchasePaymentRequestStatusCodes.Paid)
                .Select(x => x.PurchaseOrderId)
                .Distinct()
                .ToListAsync(cancellationToken);
            var contractByPurchaseOrderId = await _db.ProjectContracts.AsNoTracking()
                .Where(x => x.SourcePurchaseOrderId.HasValue && orderIds.Contains(x.SourcePurchaseOrderId.Value) && x.DeletedAt == null && x.IsActive)
                .Select(x => new { PurchaseOrderId = x.SourcePurchaseOrderId!.Value, x.ContractStatusCode })
                .ToDictionaryAsync(x => x.PurchaseOrderId, x => x.ContractStatusCode, cancellationToken);
            var poReady = orders.Count > 0 && orders.All(x =>
                contractByPurchaseOrderId.TryGetValue(x.Id, out var contractStatus)
                    ? string.Equals(contractStatus, "COMPLETED", StringComparison.OrdinalIgnoreCase)
                    : (x.Status == PurchaseOrderStatusCodes.Accepted || x.Status == PurchaseOrderStatusCodes.Completed)
                        && paymentPoIds.Contains(x.Id));

            var contractReady = false;
            if (orders.Count == 0 && procurementCase.ResultType == ProcurementResultTypes.Subcontract && procurementCase.ProjectContractId.HasValue)
            {
                var contract = await _db.ProjectContracts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == procurementCase.ProjectContractId.Value && x.IsActive, cancellationToken);
                var hasValuation = await _db.ProjectContractValuations.AsNoTracking().AnyAsync(x => x.ProjectContractId == procurementCase.ProjectContractId.Value && x.IsActive, cancellationToken);
                contractReady = contract != null && hasValuation && string.Equals(contract.ContractStatusCode, "COMPLETED", StringComparison.OrdinalIgnoreCase);
            }
            if (!poReady && !contractReady)
            {
                TempData["ErrorMessage"] = "一般採購須完成到貨驗收，且所有請款單皆由財務確認付款後才能結案；下包採購須完成估驗付款且合約狀態為已完成後，才能結案。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var now = DateTime.UtcNow;
            foreach (var po in orders.Where(x => x.Status == PurchaseOrderStatusCodes.Accepted))
            {
                po.Status = PurchaseOrderStatusCodes.Completed;
                po.CompletedAt = now;
                po.CompletedById = userId;
                po.UpdatedAt = now;
                po.UpdatedById = userId;
                await AddPurchaseOrderLogAsync(po, "Complete", "結案", userId, now, "採購案件結案，同步完成採購單。", cancellationToken, PurchaseOrderStatusCodes.Accepted);
            }
            var oldStatus = procurementCase.Status;
            procurementCase.Status = ProcurementCaseStatusCodes.Completed;
            procurementCase.UpdatedAt = now;
            procurementCase.UpdatedById = userId;
            AddCaseLog(procurementCase, oldStatus, procurementCase.Status, "Complete", "結案", userId, now,
                contractReady ? $"下包合約 #{procurementCase.ProjectContractId} 已完成估驗及履約，採購案件結案。" : "所有採購單皆已完成驗收，且請款單均已由財務確認付款，採購案件結案。");

            var pr = await _db.PurchaseRequests.FirstAsync(x => x.Id == procurementCase.PurchaseRequestId, cancellationToken);
            var oldPrStatus = pr.Status;
            pr.Status = PurchaseRequestStatusCodes.Completed;
            pr.UpdatedAt = now;
            pr.UpdatedById = userId;
            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PURCHASE_REQUEST", DocId = pr.Id, OldStatus = oldPrStatus, NewStatus = pr.Status,
                Action = "ProcurementCompleted", StepName = "採購完成", ChangedById = userId, ChangedAt = now,
                Remark = $"採購案件 {procurementCase.ProcurementNo} 已結案。"
            });
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = "採購案件已完成結案，請購單同步更新為已完成。";
            return RedirectToAction(nameof(Details), new { id });
        }

        private async Task<(ProcurementCase ProcurementCase, PurchaseOrder PurchaseOrder, string CurrentUserId)?> LoadProcessableCaseAndOrderAsync(int id, int purchaseOrderId, CancellationToken cancellationToken)
        {
            var procurementCase = await _db.ProcurementCases.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (procurementCase == null) return null;
            var po = await _db.PurchaseOrders.FirstOrDefaultAsync(x => x.Id == purchaseOrderId && x.ProcurementCaseId == id && x.IsActive, cancellationToken);
            if (po == null) return null;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var isBuyer = string.Equals(userId, procurementCase.BuyerUserId, StringComparison.OrdinalIgnoreCase);
            if (!isBuyer && !User.IsInRole("SYSTEM_ADMINISTRATOR")) throw new UnauthorizedAccessException("無採購案件處理權限。");
            return (procurementCase, po, userId);
        }

        private async Task AddPurchaseOrderLogAsync(PurchaseOrder po, string action, string stepName, string userId, DateTime now, string remark, CancellationToken cancellationToken, string? oldStatus = null)
        {
            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PURCHASE_ORDER", DocId = po.Id, OldStatus = oldStatus ?? po.Status, NewStatus = po.Status,
                Action = action, StepName = stepName, ChangedById = userId, ChangedAt = now, Remark = remark
            });
            await Task.CompletedTask;
        }

        private void AddCaseLog(ProcurementCase procurementCase, string? oldStatus, string? newStatus, string action, string stepName, string userId, DateTime now, string remark)
        {
            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROCUREMENT_CASE", DocId = procurementCase.Id, OldStatus = oldStatus, NewStatus = newStatus,
                Action = action, StepName = stepName, ChangedById = userId, ChangedAt = now, Remark = remark
            });
        }

        private async Task<Dictionary<string, string>> ResolveUserDisplayNamesAsync(IEnumerable<string?> userIds, CancellationToken cancellationToken)
        {
            var ids = userIds.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (ids.Count == 0) return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            var rows = await (
                from user in _db.Users.AsNoTracking()
                where ids.Contains(user.Id)
                join profileJoin in _db.UserProfiles.AsNoTracking() on user.Id equals profileJoin.UserId into profiles
                from profile in profiles.DefaultIfEmpty()
                join employeeJoin in _db.Employees.AsNoTracking() on profile.EmployeeId equals employeeJoin.Id into employees
                from employee in employees.DefaultIfEmpty()
                select new
                {
                    user.Id,
                    Name = employee != null && employee.DisplayName != "" ? employee.DisplayName
                        : profile != null && profile.DisplayNameOverride != null && profile.DisplayNameOverride != "" ? profile.DisplayNameOverride
                        : (user.UserName ?? user.Email ?? user.Id)
                }).ToListAsync(cancellationToken);

            return rows.ToDictionary(x => x.Id, x => x.Name, StringComparer.OrdinalIgnoreCase);
        }

        private static string? GetName(IReadOnlyDictionary<string, string> names, string? userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return null;
            return names.TryGetValue(userId, out var value) ? value : userId;
        }
    }
}
