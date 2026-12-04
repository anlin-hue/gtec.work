using GTec.Application.Procurement.PR;
using GTec.Domain.Authorization;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Procurement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Procurement.Controllers
{
    [Area("Procurement")]
    [Route("Procurement/PurchaseOrders")]
    [Authorize(Policy = ProjectPermissionCodes.ViewProcurementCases)]
    public class PurchaseOrdersController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IAuthorizationService _authorizationService;

        public PurchaseOrdersController(ApplicationDbContext db, IAuthorizationService authorizationService)
        {
            _db = db;
            _authorizationService = authorizationService;
        }

        [HttpGet("")]
        [HttpGet("Index")]
        public async Task<IActionResult> Index(
            string? keyword,
            string? status,
            string? contractState,
            int pageIndex = 1,
            int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            pageIndex = Math.Max(1, pageIndex);
            pageSize = pageSize is 10 or 20 or 50 ? pageSize : 20;
            keyword = keyword?.Trim();
            status = status?.Trim();
            contractState = contractState?.Trim().ToUpperInvariant();

            var canProcess = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ProcessProcurementCases)).Succeeded
                || User.IsInRole("SYSTEM_ADMINISTRATOR");

            var canConvert = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ConvertProcurementCaseToProjectContract)).Succeeded
                || (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ManageContracts)).Succeeded
                || User.IsInRole("SYSTEM_ADMINISTRATOR");

            var query =
                from po in _db.PurchaseOrders.AsNoTracking()
                join pcJoin in _db.ProcurementCases.AsNoTracking() on po.ProcurementCaseId equals pcJoin.Id into pcGroup
                from pc in pcGroup.DefaultIfEmpty()
                join projectJoin in _db.Projects.AsNoTracking() on po.ProjectId equals projectJoin.Id into projectGroup
                from project in projectGroup.DefaultIfEmpty()
                join contractJoin in _db.ProjectContracts.AsNoTracking().Where(x => x.DeletedAt == null)
                    on po.Id equals contractJoin.SourcePurchaseOrderId into contractGroup
                from contract in contractGroup.DefaultIfEmpty()
                where po.IsActive
                select new
                {
                    po,
                    ProcurementNo = pc != null ? pc.ProcurementNo : null,
                    ProjectNo = project != null ? project.ProjectNo : null,
                    ProjectName = project != null ? project.ProjectNameCN : null,
                    ContractId = contract != null ? (int?)contract.Id : null,
                    ContractNo = contract != null ? contract.ContractNo : null,
                    ContractName = contract != null ? contract.ContractName : null,
                    ContractStatusCode = contract != null ? contract.ContractStatusCode : null,
                    ContractValuationCount = contract != null ? _db.ProjectContractValuations.Count(v => v.ProjectContractId == contract.Id && v.DeletedAt == null && v.IsActive && v.ValuationStatusCode != "CANCELLED") : 0,
                    ContractPaidValuationCount = contract != null ? _db.ProjectContractValuations.Count(v => v.ProjectContractId == contract.Id && v.DeletedAt == null && v.IsActive && v.ValuationStatusCode == "PAID") : 0,
                    ContractHasFinalPaidValuation = contract != null && _db.ProjectContractValuations.Any(v => v.ProjectContractId == contract.Id && v.DeletedAt == null && v.IsActive && v.IsFinalPayment && v.ValuationStatusCode == "PAID"),
                    ReceiptCount = _db.PurchaseOrderReceipts.Count(r => r.PurchaseOrderId == po.Id),
                    LatestReceiptId = _db.PurchaseOrderReceipts.Where(r => r.PurchaseOrderId == po.Id).OrderByDescending(r => r.Id).Select(r => (int?)r.Id).FirstOrDefault(),
                    LatestPaymentRequestId = _db.PurchasePaymentRequests.Where(r => r.PurchaseOrderId == po.Id).OrderByDescending(r => r.Id).Select(r => (int?)r.Id).FirstOrDefault(),
                    LatestPaymentRequestStatus = _db.PurchasePaymentRequests.Where(r => r.PurchaseOrderId == po.Id).OrderByDescending(r => r.Id).Select(r => r.Status).FirstOrDefault(),
                    ContractHasDownstream = contract != null && (
                        _db.ProjectContractValuations.Any(v => v.ProjectContractId == contract.Id && v.DeletedAt == null)
                        || _db.ProjectContractBillings.Any(b => b.ProjectContractId == contract.Id && b.DeletedAt == null)
                        || _db.ProjectContractChanges.Any(c => c.ProjectContractId == contract.Id && c.DeletedAt == null)),
                    ItemCount = _db.PurchaseOrderItems.Count(x => x.PurchaseOrderId == po.Id && x.IsActive)
                };

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    x.po.PONo.Contains(keyword) ||
                    (x.ProcurementNo != null && x.ProcurementNo.Contains(keyword)) ||
                    (x.ProjectNo != null && x.ProjectNo.Contains(keyword)) ||
                    (x.ProjectName != null && x.ProjectName.Contains(keyword)) ||
                    (x.po.VendorCodeSnapshot != null && x.po.VendorCodeSnapshot.Contains(keyword)) ||
                    (x.po.VendorNameSnapshot != null && x.po.VendorNameSnapshot.Contains(keyword)) ||
                    (x.ContractNo != null && x.ContractNo.Contains(keyword)));
            }

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(x => x.po.Status == status);

            if (contractState == "CONVERTED")
                query = query.Where(x => x.ContractId.HasValue);
            else if (contractState == "NOT_CONVERTED")
                query = query.Where(x => !x.ContractId.HasValue);

            var totalCount = await query.CountAsync(cancellationToken);
            var rows = await query
                .OrderByDescending(x => x.po.OrderDate)
                .ThenByDescending(x => x.po.Id)
                .Skip((pageIndex - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            var model = rows.Select(x => new PurchaseOrderListItemViewModel
            {
                Id = x.po.Id,
                PONo = x.po.PONo,
                ProcurementCaseId = x.po.ProcurementCaseId,
                ProcurementNo = x.ProcurementNo,
                ProjectId = x.po.ProjectId,
                ProjectNo = x.ProjectNo,
                ProjectName = x.ProjectName,
                VendorId = x.po.VendorId,
                VendorCode = x.po.VendorCodeSnapshot ?? string.Empty,
                VendorName = x.po.VendorNameSnapshot ?? "-",
                Status = x.po.Status,
                // 155：PO 本身的終態優先於下游請款狀態。
                // 採購案件結案時 TryCompleteRelatedProcurementAsync 會將 PO.Status 同步為 COMPLETED；
                // 若這裡先判斷 LatestPaymentRequestStatus=PAID，清單就會錯誤顯示「已付款」而不是「已結案」。
                StatusDisplayName = string.Equals(x.po.Status, PurchaseOrderStatusCodes.Completed, StringComparison.OrdinalIgnoreCase)
                    ? (x.ContractId.HasValue ? "合約已結案" : "已結案")
                    : x.ContractId.HasValue
                        ? (string.Equals(x.ContractStatusCode, "COMPLETED", StringComparison.OrdinalIgnoreCase)
                            ? "合約已結案"
                            : x.ContractValuationCount > 0 && x.ContractValuationCount == x.ContractPaidValuationCount && x.ContractHasFinalPaidValuation
                                ? "估驗付款完成"
                                : x.ContractValuationCount > 0 ? "估驗中" : "已建立下包合約")
                        : string.Equals(x.LatestPaymentRequestStatus, PurchasePaymentRequestStatusCodes.Paid, StringComparison.OrdinalIgnoreCase)
                            ? "已付款"
                            : string.Equals(x.LatestPaymentRequestStatus, PurchasePaymentRequestStatusCodes.SentToFinance, StringComparison.OrdinalIgnoreCase)
                                ? "已送財務"
                                : string.Equals(x.LatestPaymentRequestStatus, PurchasePaymentRequestStatusCodes.PendingApproval, StringComparison.OrdinalIgnoreCase)
                                    ? "請款簽核中"
                                    : string.Equals(x.LatestPaymentRequestStatus, PurchasePaymentRequestStatusCodes.Draft, StringComparison.OrdinalIgnoreCase)
                                        ? "已請款"
                                        : PurchaseOrderStatusCodes.GetDisplayName(x.po.Status),
                CurrencyCode = x.po.CurrencyCode,
                TotalAmount = x.po.TotalAmount,
                OrderDate = x.po.OrderDate,
                ApprovedAt = x.po.ApprovedAt,
                ItemCount = x.ItemCount,
                ProjectContractId = x.ContractId,
                ProjectContractNo = x.ContractNo,
                ProjectContractName = x.ContractName,
                ProjectContractStatusCode = x.ContractStatusCode,
                CanConvertToContract = canConvert
                    && x.po.ProjectId.HasValue
                    && x.po.Status == PurchaseOrderStatusCodes.Approved
                    && !x.ContractId.HasValue,
                CanCancelContractConversion = canConvert
                    && x.ContractId.HasValue
                    && !x.ContractHasDownstream
                    && (string.Equals(x.ContractStatusCode, "SIGNED", StringComparison.OrdinalIgnoreCase) || string.Equals(x.ContractStatusCode, "DRAFT", StringComparison.OrdinalIgnoreCase)),
                CanMarkOrdered = canProcess
                    && x.po.ProcurementCaseId.HasValue
                    && x.po.Status == PurchaseOrderStatusCodes.Approved
                    && !x.ContractId.HasValue,
                CanReceive = canProcess && x.po.ProcurementCaseId.HasValue && (x.po.Status == PurchaseOrderStatusCodes.Ordered || x.po.Status == PurchaseOrderStatusCodes.PartialReceived),
                ReceiptCount = x.ReceiptCount,
                LatestReceiptId = x.LatestReceiptId,
                LatestPaymentRequestId = x.LatestPaymentRequestId,
                CanCreatePaymentRequest = canProcess
                    && !x.ContractId.HasValue
                    && x.po.ProcurementCaseId.HasValue
                    && x.LatestReceiptId.HasValue
                    && !x.LatestPaymentRequestId.HasValue
                    && (x.po.Status == PurchaseOrderStatusCodes.Accepted || x.po.Status == PurchaseOrderStatusCodes.Completed)
            }).ToList();

            ViewBag.Keyword = keyword ?? string.Empty;
            ViewBag.Status = status ?? string.Empty;
            ViewBag.ContractState = contractState ?? string.Empty;
            ViewBag.PageIndex = pageIndex;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalCount = totalCount;
            return View(model);
        }
    }
}
