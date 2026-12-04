using GTec.Application.Procurement.PR;
using GTec.Domain.Authorization;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Procurement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GTec.Procurix.Web.Areas.Procurement.Controllers
{
    [Area("Procurement")]
    [Route("Procurement/QuotationComparisons")]
    [Authorize(Policy = ProjectPermissionCodes.ViewProcurementCases)]
    public class ProcurementQuotationComparisonsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IAuthorizationService _authorizationService;

        public ProcurementQuotationComparisonsController(ApplicationDbContext db, IAuthorizationService authorizationService)
        {
            _db = db;
            _authorizationService = authorizationService;
        }

        [HttpGet("")]
        [HttpGet("Case/{procurementCaseId:int}")]
        public async Task<IActionResult> Index(int? procurementCaseId, CancellationToken cancellationToken)
        {
            if (!procurementCaseId.HasValue || procurementCaseId.Value <= 0)
                return RedirectToAction("Index", "ProcurementCases", new { area = "Procurement" });

            var caseModel = await (
                from procurementCase in _db.ProcurementCases.AsNoTracking()
                join purchaseRequest in _db.PurchaseRequests.AsNoTracking()
                    on procurementCase.PurchaseRequestId equals purchaseRequest.Id
                where procurementCase.Id == procurementCaseId.Value
                      && procurementCase.IsActive
                      && purchaseRequest.IsActive
                select new ProcurementInquiryCaseViewModel
                {
                    ProcurementCaseId = procurementCase.Id,
                    ProcurementNo = procurementCase.ProcurementNo,
                    PurchaseRequestId = purchaseRequest.Id,
                    PurchaseRequestNo = purchaseRequest.RequestNo,
                    ProjectNo = purchaseRequest.ProjectId.HasValue
                        ? _db.Projects.Where(x => x.Id == purchaseRequest.ProjectId.Value).Select(x => x.ProjectNo).FirstOrDefault()
                        : null,
                    ProjectName = purchaseRequest.ProjectId.HasValue
                        ? _db.Projects.Where(x => x.Id == purchaseRequest.ProjectId.Value).Select(x => x.ProjectNameCN).FirstOrDefault()
                        : null,
                    BuyerName = _db.UserProfiles.Where(x => x.UserId == procurementCase.BuyerUserId)
                        .Select(x => x.DisplayNameOverride).FirstOrDefault(),
                    CaseStatus = procurementCase.Status
                }).FirstOrDefaultAsync(cancellationToken);

            if (caseModel == null)
            {
                TempData["ErrorMessage"] = "找不到指定的採購案件。";
                return RedirectToAction("Index", "ProcurementCases", new { area = "Procurement" });
            }

            caseModel.CaseStatusDisplayName = ProcurementCaseStatusCodes.GetDisplayName(caseModel.CaseStatus);
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var canProcessPermission = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ProcessProcurementCases)).Succeeded;
            var buyerUserId = await _db.ProcurementCases.AsNoTracking()
                .Where(x => x.Id == procurementCaseId.Value)
                .Select(x => x.BuyerUserId)
                .FirstAsync(cancellationToken);
            caseModel.CanProcess = canProcessPermission &&
                (User.IsInRole("SYSTEM_ADMINISTRATOR") ||
                 (!string.IsNullOrWhiteSpace(currentUserId) && string.Equals(currentUserId, buyerUserId, StringComparison.OrdinalIgnoreCase)));

            var inquiryRows = await _db.ProcurementInquiries.AsNoTracking()
                .Where(x => x.ProcurementCaseId == procurementCaseId.Value && x.IsActive)
                .OrderByDescending(x => x.RoundNo).ThenByDescending(x => x.Id)
                .Select(x => new ProcurementQuotationComparisonHistoryItemViewModel
                {
                    InquiryId = x.Id,
                    InquiryNo = x.InquiryNo,
                    RoundNo = x.RoundNo,
                    InquiryStatus = x.Status,
                    InquiryDate = x.InquiryDate,
                    CurrencyCode = x.CurrencyCode,
                    VendorCount = _db.ProcurementInquiryVendors.Count(v => v.ProcurementInquiryId == x.Id && v.IsActive),
                    ItemCount = _db.ProcurementInquiryItems.Count(i => i.ProcurementInquiryId == x.Id && i.IsActive)
                })
                .ToListAsync(cancellationToken);

            var latestInquiryId = inquiryRows.FirstOrDefault()?.InquiryId;
            var inquiryIds = inquiryRows.Select(x => x.InquiryId).ToList();
            var inquiryVendorRows = await _db.ProcurementInquiryVendors.AsNoTracking()
                .Where(x => inquiryIds.Contains(x.ProcurementInquiryId) && x.IsActive)
                .Select(x => new { x.Id, x.ProcurementInquiryId })
                .ToListAsync(cancellationToken);
            var inquiryVendorIds = inquiryVendorRows.Select(x => x.Id).ToList();
            var submittedQuotationVendorIds = await _db.ProcurementVendorQuotations.AsNoTracking()
                .Where(x => inquiryVendorIds.Contains(x.ProcurementInquiryVendorId)
                            && x.IsActive
                            && x.Status == ProcurementVendorQuotationStatusCodes.Submitted)
                .Select(x => x.ProcurementInquiryVendorId)
                .ToListAsync(cancellationToken);

            var recommendations = await _db.ProcurementRecommendations.AsNoTracking()
                .Where(x => inquiryIds.Contains(x.ProcurementInquiryId) && x.IsActive)
                .ToListAsync(cancellationToken);
            var recommendationIds = recommendations.Select(x => x.Id).ToList();
            var recommendationItems = await _db.ProcurementRecommendationItems.AsNoTracking()
                .Where(x => recommendationIds.Contains(x.ProcurementRecommendationId))
                .ToListAsync(cancellationToken);
            var selectedQuoteItemIds = recommendationItems
                .Where(x => x.ProcurementVendorQuotationItemId > 0)
                .Select(x => x.ProcurementVendorQuotationItemId)
                .Distinct()
                .ToList();
            var selectedQuoteAmounts = await _db.ProcurementVendorQuotationItems.AsNoTracking()
                .Where(x => selectedQuoteItemIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.LineAmount, cancellationToken);

            foreach (var row in inquiryRows)
            {
                row.InquiryStatusDisplayName = ProcurementInquiryStatusCodes.GetDisplayName(row.InquiryStatus);
                row.IsLatest = latestInquiryId == row.InquiryId;
                var vendorIdsForInquiry = inquiryVendorRows
                    .Where(x => x.ProcurementInquiryId == row.InquiryId)
                    .Select(x => x.Id)
                    .ToHashSet();
                row.SubmittedVendorCount = submittedQuotationVendorIds.Count(vendorIdsForInquiry.Contains);

                var recommendation = recommendations.FirstOrDefault(x => x.ProcurementInquiryId == row.InquiryId);
                if (recommendation == null)
                {
                    row.RecommendationStatusDisplayName = "尚未建立";
                    continue;
                }

                row.RecommendationStatus = recommendation.Status;
                row.RecommendationStatusDisplayName = ProcurementRecommendationStatusCodes.GetDisplayName(recommendation.Status);
                var selectedItems = recommendationItems.Where(x => x.ProcurementRecommendationId == recommendation.Id).ToList();
                row.SelectedItemCount = selectedItems.Select(x => x.ProcurementInquiryItemId).Distinct().Count();
                row.RecommendedSubtotalAmount = selectedItems.Sum(x => x.RecommendedAmount > 0m
                    ? x.RecommendedAmount
                    : selectedQuoteAmounts.TryGetValue(x.ProcurementVendorQuotationItemId, out var amount)
                        ? amount
                        : 0m);

                var vendorGroups = selectedItems
                    .GroupBy(x => x.VendorNameSnapshot)
                    .Select(g => $"{g.Key} {g.Count()} 項")
                    .ToList();
                row.DecisionSummary = vendorGroups.Count > 0
                    ? string.Join("；", vendorGroups)
                    : "尚未選商";
            }

            var purchaseRequestItems = await _db.PurchaseRequestItems.AsNoTracking()
                .Where(x => x.PurchaseRequestId == caseModel.PurchaseRequestId && x.IsActive)
                .Select(x => new { x.Id, x.LineNo, x.Description, x.Quantity, x.Unit })
                .ToListAsync(cancellationToken);

            var finalDecisionRows = await (
                from recommendationItem in _db.ProcurementRecommendationItems.AsNoTracking()
                join recommendation in _db.ProcurementRecommendations.AsNoTracking()
                    on recommendationItem.ProcurementRecommendationId equals recommendation.Id
                join inquiryItem in _db.ProcurementInquiryItems.AsNoTracking()
                    on recommendationItem.ProcurementInquiryItemId equals inquiryItem.Id
                join inquiry in _db.ProcurementInquiries.AsNoTracking()
                    on inquiryItem.ProcurementInquiryId equals inquiry.Id
                join quoteItem in _db.ProcurementVendorQuotationItems.AsNoTracking()
                    on recommendationItem.ProcurementVendorQuotationItemId equals quoteItem.Id
                where recommendation.ProcurementCaseId == procurementCaseId.Value
                      && recommendation.IsActive
                      && inquiryItem.IsActive
                      && inquiry.IsActive
                      && quoteItem.IsActive
                      && (inquiry.Status == ProcurementInquiryStatusCodes.ComparisonCompleted
                          || inquiry.Status == ProcurementInquiryStatusCodes.Closed)
                select new
                {
                    inquiryItem.PurchaseRequestItemId,
                    inquiry.RoundNo,
                    inquiry.InquiryNo,
                    recommendationItem.VendorNameSnapshot,
                    recommendationItem.Quantity,
                    recommendationItem.UnitSnapshot,
                    recommendationItem.RecommendedUnitPrice,
                    recommendationItem.RecommendedAmount,
                    RecommendationItemId = recommendationItem.Id
                }).ToListAsync(cancellationToken);

            var finalResultItems = finalDecisionRows
                .Join(purchaseRequestItems,
                    decision => decision.PurchaseRequestItemId,
                    item => item.Id,
                    (decision, item) => new ProcurementFinalResultItemViewModel
                    {
                        PurchaseRequestItemId = item.Id,
                        LineNo = item.LineNo,
                        Description = item.Description,
                        RoundNo = decision.RoundNo,
                        InquiryNo = decision.InquiryNo,
                        VendorName = decision.VendorNameSnapshot,
                        Quantity = decision.Quantity,
                        Unit = decision.UnitSnapshot ?? item.Unit ?? string.Empty,
                        RecommendedUnitPrice = decision.RecommendedUnitPrice,
                        RecommendedAmount = decision.RecommendedAmount
                    })
                .OrderBy(x => x.LineNo)
                .ThenBy(x => x.RoundNo)
                .ThenBy(x => x.VendorName)
                .ToList();

            var allocatedQuantities = finalDecisionRows
                .GroupBy(x => x.PurchaseRequestItemId)
                .ToDictionary(x => x.Key, x => x.Sum(y => y.Quantity));
            var totalPurchaseRequestItemCount = purchaseRequestItems.Count;
            var resolvedPurchaseRequestItemCount = purchaseRequestItems.Count(item =>
                allocatedQuantities.GetValueOrDefault(item.Id) >= item.Quantity);
            var latestInquiry = inquiryRows.FirstOrDefault();
            var canFinalizeProcurementResult = caseModel.CanProcess
                && caseModel.CaseStatus == ProcurementCaseStatusCodes.Comparison
                && latestInquiry != null
                && latestInquiry.InquiryStatus == ProcurementInquiryStatusCodes.ComparisonCompleted
                && totalPurchaseRequestItemCount > 0
                && resolvedPurchaseRequestItemCount == totalPurchaseRequestItemCount;

            return View(new ProcurementQuotationComparisonIndexViewModel
            {
                Case = caseModel,
                Items = inquiryRows,
                FinalResultItems = finalResultItems,
                TotalPurchaseRequestItemCount = totalPurchaseRequestItemCount,
                ResolvedPurchaseRequestItemCount = resolvedPurchaseRequestItemCount,
                CanFinalizeProcurementResult = canFinalizeProcurementResult
            });
        }

        [HttpGet("Case/{procurementCaseId:int}/Recommendation")]
        public async Task<IActionResult> Recommendation(int procurementCaseId, CancellationToken cancellationToken)
        {
            var caseModel = await (
                from procurementCase in _db.ProcurementCases.AsNoTracking()
                join purchaseRequest in _db.PurchaseRequests.AsNoTracking()
                    on procurementCase.PurchaseRequestId equals purchaseRequest.Id
                where procurementCase.Id == procurementCaseId && procurementCase.IsActive && purchaseRequest.IsActive
                select new ProcurementInquiryCaseViewModel
                {
                    ProcurementCaseId = procurementCase.Id,
                    ProcurementNo = procurementCase.ProcurementNo,
                    PurchaseRequestId = purchaseRequest.Id,
                    PurchaseRequestNo = purchaseRequest.RequestNo,
                    ProjectNo = purchaseRequest.ProjectId.HasValue
                        ? _db.Projects.Where(x => x.Id == purchaseRequest.ProjectId.Value).Select(x => x.ProjectNo).FirstOrDefault()
                        : null,
                    ProjectName = purchaseRequest.ProjectId.HasValue
                        ? _db.Projects.Where(x => x.Id == purchaseRequest.ProjectId.Value).Select(x => x.ProjectNameCN).FirstOrDefault()
                        : null,
                    BuyerName = _db.UserProfiles.Where(x => x.UserId == procurementCase.BuyerUserId)
                        .Select(x => x.DisplayNameOverride).FirstOrDefault(),
                    CaseStatus = procurementCase.Status
                }).FirstOrDefaultAsync(cancellationToken);

            if (caseModel == null) return NotFound();
            caseModel.CaseStatusDisplayName = ProcurementCaseStatusCodes.GetDisplayName(caseModel.CaseStatus);

            if (caseModel.CaseStatus is ProcurementCaseStatusCodes.Open or ProcurementCaseStatusCodes.Quotation or ProcurementCaseStatusCodes.Comparison)
            {
                TempData["ErrorMessage"] = "請先於比價紀錄確認全案採購結果，再進入採購建議。";
                return RedirectToAction(nameof(Index), new { procurementCaseId });
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var canProcessPermission = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ProcessProcurementCases)).Succeeded;
            var buyerUserId = await _db.ProcurementCases.AsNoTracking()
                .Where(x => x.Id == procurementCaseId)
                .Select(x => x.BuyerUserId)
                .FirstAsync(cancellationToken);
            var canProcess = canProcessPermission &&
                (User.IsInRole("SYSTEM_ADMINISTRATOR") ||
                 (!string.IsNullOrWhiteSpace(currentUserId) && string.Equals(currentUserId, buyerUserId, StringComparison.OrdinalIgnoreCase)));
            caseModel.CanProcess = canProcess;

            var recommendation = await _db.ProcurementCaseRecommendations.AsNoTracking()
                .FirstOrDefaultAsync(x => x.ProcurementCaseId == procurementCaseId && x.IsActive, cancellationToken);
            if (recommendation == null)
            {
                TempData["ErrorMessage"] = "找不到案件級採購建議主檔，請先執行 008 資料庫更新腳本。";
                return RedirectToAction(nameof(Index), new { procurementCaseId });
            }

            var finalResultItems = await GetFinalResultItemsAsync(procurementCaseId, caseModel.PurchaseRequestId, cancellationToken);
            var subtotal = finalResultItems.Sum(x => x.RecommendedAmount);
            var model = new ProcurementCaseRecommendationViewModel
            {
                Case = caseModel,
                FinalResultItems = finalResultItems,
                RecommendedSubtotalAmount = subtotal,
                CurrencyCode = recommendation.CurrencyCode,
                Status = recommendation.Status,
                StatusDisplayName = ProcurementRecommendationStatusCodes.GetDisplayName(recommendation.Status),
                RecommendationSummary = recommendation.RecommendationSummary ?? string.Empty,
                ProcurementComment = recommendation.ProcurementComment ?? string.Empty,
                PaperSubmittedAt = recommendation.PaperSubmittedAt,
                ReturnedAt = recommendation.ReturnedAt,
                ApprovedAt = recommendation.ApprovedAt,
                ReturnReason = recommendation.ReturnReason ?? string.Empty,
                CanEdit = canProcess && (recommendation.Status == ProcurementRecommendationStatusCodes.Draft || recommendation.Status == ProcurementRecommendationStatusCodes.Returned),
                CanSubmitPaperApproval = canProcess && (recommendation.Status == ProcurementRecommendationStatusCodes.Draft || recommendation.Status == ProcurementRecommendationStatusCodes.Returned),
                CanReturnPaperApproval = canProcess && recommendation.Status == ProcurementRecommendationStatusCodes.PaperApprovalPending,
                CanCompletePaperApproval = canProcess && recommendation.Status == ProcurementRecommendationStatusCodes.PaperApprovalPending
            };

            return View("Recommendation", model);
        }

        [HttpPost("Case/{procurementCaseId:int}/Recommendation/save")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> SaveCaseRecommendation(int procurementCaseId, SaveProcurementCaseRecommendationViewModel input, CancellationToken cancellationToken)
        {
            var recommendation = await _db.ProcurementCaseRecommendations
                .FirstOrDefaultAsync(x => x.ProcurementCaseId == procurementCaseId && x.IsActive, cancellationToken);
            if (recommendation == null) return NotFound();
            if (recommendation.Status != ProcurementRecommendationStatusCodes.Draft && recommendation.Status != ProcurementRecommendationStatusCodes.Returned)
            {
                TempData["ErrorMessage"] = "目前採購建議狀態不可修改草稿。";
                return RedirectToAction(nameof(Recommendation), new { procurementCaseId });
            }

            if (!await CanProcessProcurementCaseAsync(procurementCaseId, cancellationToken)) return Forbid();

            var purchaseRequestId = await _db.ProcurementCases.AsNoTracking()
                .Where(x => x.Id == procurementCaseId && x.IsActive)
                .Select(x => (int?)x.PurchaseRequestId)
                .FirstOrDefaultAsync(cancellationToken);
            if (!purchaseRequestId.HasValue) return NotFound();

            var finalItems = await GetFinalResultItemsAsync(procurementCaseId, purchaseRequestId.Value, cancellationToken);
            if (!await AreAllPurchaseRequestItemsAllocatedAsync(procurementCaseId, purchaseRequestId.Value, cancellationToken))
            {
                TempData["ErrorMessage"] = "全案採購結果尚未完整，無法儲存案件級採購建議。";
                return RedirectToAction(nameof(Recommendation), new { procurementCaseId });
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            recommendation.RecommendationSummary = (input.RecommendationSummary ?? string.Empty).Trim();
            recommendation.ProcurementComment = (input.ProcurementComment ?? string.Empty).Trim();
            recommendation.RecommendedSubtotalAmount = finalItems.Sum(x => x.RecommendedAmount);
            recommendation.UpdatedById = userId;
            recommendation.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);

            TempData["SuccessMessage"] = "採購建議草稿已儲存。";
            return RedirectToAction(nameof(Recommendation), new { procurementCaseId });
        }

        [HttpPost("Case/{procurementCaseId:int}/Recommendation/submit-paper-approval")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> SubmitCaseRecommendationPaperApproval(int procurementCaseId, CancellationToken cancellationToken)
        {
            var recommendation = await _db.ProcurementCaseRecommendations
                .FirstOrDefaultAsync(x => x.ProcurementCaseId == procurementCaseId && x.IsActive, cancellationToken);
            if (recommendation == null) return NotFound();
            if (recommendation.Status != ProcurementRecommendationStatusCodes.Draft && recommendation.Status != ProcurementRecommendationStatusCodes.Returned)
            {
                TempData["ErrorMessage"] = "目前採購建議狀態不可送紙本核准。";
                return RedirectToAction(nameof(Recommendation), new { procurementCaseId });
            }
            if (!await CanProcessProcurementCaseAsync(procurementCaseId, cancellationToken)) return Forbid();
            if (string.IsNullOrWhiteSpace(recommendation.RecommendationSummary) || string.IsNullOrWhiteSpace(recommendation.ProcurementComment))
            {
                TempData["ErrorMessage"] = "請先完成採購建議說明與採購人員意見並儲存草稿。";
                return RedirectToAction(nameof(Recommendation), new { procurementCaseId });
            }

            var now = DateTime.UtcNow;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            recommendation.Status = ProcurementRecommendationStatusCodes.PaperApprovalPending;
            recommendation.PaperSubmittedById = userId;
            recommendation.PaperSubmittedAt = now;
            recommendation.ReturnedById = null;
            recommendation.ReturnedAt = null;
            recommendation.ReturnReason = null;
            recommendation.UpdatedById = userId;
            recommendation.UpdatedAt = now;
            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROCUREMENT_CASE", DocId = procurementCaseId,
                OldStatus = ProcurementCaseStatusCodes.Proposal, NewStatus = ProcurementCaseStatusCodes.Proposal,
                Action = "SubmitCaseRecommendationPaperApproval", StepName = "採購建議紙本核准",
                ChangedById = userId, ChangedAt = now, Remark = "案件級採購建議已送紙本核准。"
            });
            await _db.SaveChangesAsync(cancellationToken);

            TempData["SuccessMessage"] = "採購建議已送紙本核准。";
            return RedirectToAction(nameof(Recommendation), new { procurementCaseId });
        }

        [HttpPost("Case/{procurementCaseId:int}/Recommendation/return-paper-approval")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> ReturnCaseRecommendationPaperApproval(int procurementCaseId, string? returnReason, CancellationToken cancellationToken)
        {
            var recommendation = await _db.ProcurementCaseRecommendations
                .FirstOrDefaultAsync(x => x.ProcurementCaseId == procurementCaseId && x.IsActive, cancellationToken);
            if (recommendation == null) return NotFound();
            if (recommendation.Status != ProcurementRecommendationStatusCodes.PaperApprovalPending)
            {
                TempData["ErrorMessage"] = "目前採購建議不在紙本核准中。";
                return RedirectToAction(nameof(Recommendation), new { procurementCaseId });
            }
            if (!await CanProcessProcurementCaseAsync(procurementCaseId, cancellationToken)) return Forbid();
            if (string.IsNullOrWhiteSpace(returnReason))
            {
                TempData["ErrorMessage"] = "請輸入退回原因。";
                return RedirectToAction(nameof(Recommendation), new { procurementCaseId });
            }

            var now = DateTime.UtcNow;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            recommendation.Status = ProcurementRecommendationStatusCodes.Returned;
            recommendation.ReturnedById = userId;
            recommendation.ReturnedAt = now;
            recommendation.ReturnReason = returnReason.Trim();
            recommendation.UpdatedById = userId;
            recommendation.UpdatedAt = now;
            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROCUREMENT_CASE", DocId = procurementCaseId,
                OldStatus = ProcurementCaseStatusCodes.Proposal, NewStatus = ProcurementCaseStatusCodes.Proposal,
                Action = "ReturnCaseRecommendationPaperApproval", StepName = "採購建議紙本核准",
                ChangedById = userId, ChangedAt = now, Remark = recommendation.ReturnReason
            });
            await _db.SaveChangesAsync(cancellationToken);

            TempData["SuccessMessage"] = "採購建議已退回修改。";
            return RedirectToAction(nameof(Recommendation), new { procurementCaseId });
        }

        [HttpPost("Case/{procurementCaseId:int}/Recommendation/complete-paper-approval")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> CompleteCaseRecommendationPaperApproval(int procurementCaseId, CancellationToken cancellationToken)
        {
            var recommendation = await _db.ProcurementCaseRecommendations
                .FirstOrDefaultAsync(x => x.ProcurementCaseId == procurementCaseId && x.IsActive, cancellationToken);
            if (recommendation == null) return NotFound();
            if (recommendation.Status != ProcurementRecommendationStatusCodes.PaperApprovalPending)
            {
                TempData["ErrorMessage"] = "目前採購建議不在紙本核准中。";
                return RedirectToAction(nameof(Recommendation), new { procurementCaseId });
            }
            if (!await CanProcessProcurementCaseAsync(procurementCaseId, cancellationToken)) return Forbid();

            var procurementCase = await _db.ProcurementCases.FirstOrDefaultAsync(x => x.Id == procurementCaseId && x.IsActive, cancellationToken);
            if (procurementCase == null) return NotFound();

            var now = DateTime.UtcNow;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            recommendation.Status = ProcurementRecommendationStatusCodes.Approved;
            recommendation.ApprovedById = userId;
            recommendation.ApprovedAt = now;
            recommendation.UpdatedById = userId;
            recommendation.UpdatedAt = now;
            var oldStatus = procurementCase.Status;
            procurementCase.Status = ProcurementCaseStatusCodes.Approved;
            procurementCase.UpdatedById = userId;
            procurementCase.UpdatedAt = now;
            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROCUREMENT_CASE", DocId = procurementCaseId,
                OldStatus = oldStatus, NewStatus = procurementCase.Status,
                Action = "CompleteCaseRecommendationPaperApproval", StepName = "採購核定",
                ChangedById = userId, ChangedAt = now,
                Remark = "案件級採購建議紙本核准完成，系統確認採購核定；可進入 PO / 下包合約轉單階段。"
            });
            await _db.SaveChangesAsync(cancellationToken);

            TempData["SuccessMessage"] = "紙本採購核定已完成。";
            return RedirectToAction(nameof(Recommendation), new { procurementCaseId });
        }

        [HttpGet("{inquiryId:int}")]
        public async Task<IActionResult> Details(int inquiryId, CancellationToken cancellationToken)
        {
            var header = await (
                from inquiry in _db.ProcurementInquiries.AsNoTracking()
                join procurementCase in _db.ProcurementCases.AsNoTracking()
                    on inquiry.ProcurementCaseId equals procurementCase.Id
                join purchaseRequest in _db.PurchaseRequests.AsNoTracking()
                    on procurementCase.PurchaseRequestId equals purchaseRequest.Id
                where inquiry.Id == inquiryId && inquiry.IsActive && procurementCase.IsActive && purchaseRequest.IsActive
                select new
                {
                    Inquiry = inquiry,
                    ProcurementNo = procurementCase.ProcurementNo,
                    PurchaseRequestId = purchaseRequest.Id,
                    PurchaseRequestNo = purchaseRequest.RequestNo,
                    ProcurementCaseStatus = procurementCase.Status,
                    procurementCase.BuyerUserId
                }).FirstOrDefaultAsync(cancellationToken);

            if (header == null) return NotFound();

            var vendors = await (
                from vendor in _db.ProcurementInquiryVendors.AsNoTracking()
                join quotation in _db.ProcurementVendorQuotations.AsNoTracking().Where(x => x.IsActive)
                    on vendor.Id equals quotation.ProcurementInquiryVendorId into quotationGroup
                from quotation in quotationGroup.DefaultIfEmpty()
                where vendor.ProcurementInquiryId == inquiryId && vendor.IsActive
                orderby vendor.SortOrder, vendor.Id
                select new ProcurementQuotationComparisonVendorViewModel
                {
                    InquiryVendorId = vendor.Id,
                    QuotationId = quotation == null ? null : quotation.Id,
                    VendorCode = vendor.VendorCodeSnapshot ?? string.Empty,
                    VendorName = vendor.VendorNameSnapshot,
                    QuotationStatus = quotation == null ? string.Empty : quotation.Status,
                    QuotationNo = quotation == null ? string.Empty : quotation.QuotationNo,
                    CurrencyCode = quotation == null ? header.Inquiry.CurrencyCode : quotation.CurrencyCode,
                    SubtotalAmount = quotation == null ? null : quotation.SubtotalAmount,
                    DiscountAmount = quotation == null ? null : quotation.DiscountAmount,
                    FreightAmount = quotation == null ? null : quotation.FreightAmount,
                    TaxAmount = quotation == null ? null : quotation.TaxAmount,
                    TotalAmount = quotation == null ? null : quotation.TotalAmount,
                    ExpectedDeliveryDate = quotation == null ? null : quotation.ExpectedDeliveryDate,
                    LeadTimeDays = quotation == null ? null : quotation.LeadTimeDays,
                    ValidUntilDate = quotation == null ? null : quotation.ValidUntilDate,
                    PaymentTerm = quotation == null ? string.Empty : (quotation.PaymentTermText ?? quotation.PaymentTermCode ?? string.Empty),
                    DeliveryTerm = quotation == null ? string.Empty : (quotation.DeliveryTermText ?? quotation.DeliveryTermCode ?? string.Empty),
                    WarrantyTerm = quotation == null ? string.Empty : (quotation.WarrantyText ?? quotation.WarrantyTermCode ?? string.Empty),
                    IsSubmitted = quotation != null && quotation.Status == ProcurementVendorQuotationStatusCodes.Submitted
                }).ToListAsync(cancellationToken);

            foreach (var vendor in vendors)
                vendor.QuotationStatusDisplayName = string.IsNullOrEmpty(vendor.QuotationStatus)
                    ? "尚未報價"
                    : ProcurementVendorQuotationStatusCodes.GetDisplayName(vendor.QuotationStatus);

            // 報價比較以未稅總額為主基準；稅額與含稅總額作為付款資訊輔助。
            // 未稅總額採 TotalAmount - TaxAmount，可完整反映整單折讓與運費後的實際未稅應付額。
            foreach (var vendor in vendors.Where(x => x.IsSubmitted && x.TotalAmount.HasValue))
            {
                vendor.UntaxedTotalAmount = vendor.TotalAmount.Value - (vendor.TaxAmount ?? 0m);
            }
            var submittedUntaxedTotals = vendors.Where(x => x.IsSubmitted && x.UntaxedTotalAmount.HasValue)
                .Select(x => x.UntaxedTotalAmount!.Value).ToList();
            if (submittedUntaxedTotals.Count > 0)
            {
                var lowestUntaxedTotal = submittedUntaxedTotals.Min();
                foreach (var vendor in vendors.Where(x => x.IsSubmitted && x.UntaxedTotalAmount.HasValue))
                {
                    vendor.IsLowestUntaxedTotal = vendor.UntaxedTotalAmount == lowestUntaxedTotal;
                    vendor.UntaxedTotalDifference = vendor.UntaxedTotalAmount - lowestUntaxedTotal;
                    // 保留既有欄位相容 Report，但最低價定義統一改為未稅。
                    vendor.IsLowestTotal = vendor.IsLowestUntaxedTotal;
                    vendor.TotalDifference = vendor.UntaxedTotalDifference;
                }
            }

            var inquiryItems = await _db.ProcurementInquiryItems.AsNoTracking()
                .Where(x => x.ProcurementInquiryId == inquiryId && x.IsActive)
                .OrderBy(x => x.LineNo)
                .ToListAsync(cancellationToken);

            var quotationIds = vendors.Where(x => x.QuotationId.HasValue).Select(x => x.QuotationId!.Value).ToList();
            var quotationItems = await _db.ProcurementVendorQuotationItems.AsNoTracking()
                .Where(x => quotationIds.Contains(x.ProcurementVendorQuotationId) && x.IsActive)
                .ToListAsync(cancellationToken);

            var model = new ProcurementQuotationComparisonViewModel
            {
                ProcurementCaseId = header.Inquiry.ProcurementCaseId,
                ProcurementNo = header.ProcurementNo,
                PurchaseRequestNo = header.PurchaseRequestNo,
                InquiryId = inquiryId,
                InquiryNo = header.Inquiry.InquiryNo,
                RoundNo = header.Inquiry.RoundNo,
                CurrencyCode = header.Inquiry.CurrencyCode,
                InquiryStatus = header.Inquiry.Status,
                ProcurementCaseStatus = header.ProcurementCaseStatus,
                Vendors = vendors
            };

            var latestInquiryId = await _db.ProcurementInquiries.AsNoTracking()
                .Where(x => x.ProcurementCaseId == header.Inquiry.ProcurementCaseId && x.IsActive)
                .OrderByDescending(x => x.RoundNo).ThenByDescending(x => x.Id)
                .Select(x => x.Id).FirstAsync(cancellationToken);
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var canProcessPermission = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ProcessProcurementCases)).Succeeded;
            var isBuyer = !string.IsNullOrWhiteSpace(currentUserId) && string.Equals(currentUserId, header.BuyerUserId, StringComparison.OrdinalIgnoreCase);
            var isSystemAdministrator = User.IsInRole("SYSTEM_ADMINISTRATOR");
            var canProcessComparison = latestInquiryId == inquiryId && canProcessPermission && (isBuyer || isSystemAdministrator);
            model.CanEditRecommendation = canProcessComparison &&
                header.Inquiry.Status == ProcurementInquiryStatusCodes.QuotationCompleted;

            var savedRecommendation = await _db.ProcurementRecommendations.AsNoTracking()
                .FirstOrDefaultAsync(x => x.ProcurementInquiryId == inquiryId && x.IsActive, cancellationToken);
            Dictionary<int, List<ProcurementRecommendationItem>> savedItems = new();
            if (savedRecommendation != null)
            {
                model.RecommendationId = savedRecommendation.Id;
                model.RecommendationStatus = savedRecommendation.Status;
                model.RecommendationStatusDisplayName = ProcurementRecommendationStatusCodes.GetDisplayName(savedRecommendation.Status);
                model.SelectionReason = savedRecommendation.SelectionReason ?? string.Empty;
                model.ProcurementComment = savedRecommendation.ProcurementComment ?? string.Empty;
                model.PaperSubmittedAt = savedRecommendation.PaperSubmittedAt;
                model.ApprovedAt = savedRecommendation.ApprovedAt;
                model.ReturnedAt = savedRecommendation.ReturnedAt;
                model.ReturnReason = savedRecommendation.ReturnReason ?? string.Empty;
                var savedItemRows = await _db.ProcurementRecommendationItems.AsNoTracking()
                    .Where(x => x.ProcurementRecommendationId == savedRecommendation.Id)
                    .ToListAsync(cancellationToken);
                savedItems = savedItemRows
                    .GroupBy(x => x.ProcurementInquiryItemId)
                    .ToDictionary(x => x.Key, x => x.OrderBy(y => y.Id).ToList());

                // 比價結果以 RecommendationItem 綁定的正式報價品項為唯一金額來源。
                // 不依賴 Recommendation 主檔可能尚未同步的歷史小計；即使 RecommendedAmount 曾為 0，
                // 仍由正式報價品項 LineAmount 回復本輪已採用未稅總額。
                if (savedItemRows.Count > 0)
                {
                    var savedQuoteItemIds = savedItemRows
                        .Where(x => x.ProcurementVendorQuotationItemId > 0)
                        .Select(x => x.ProcurementVendorQuotationItemId)
                        .Distinct()
                        .ToList();
                    var savedQuoteAmounts = await _db.ProcurementVendorQuotationItems.AsNoTracking()
                        .Where(x => savedQuoteItemIds.Contains(x.Id))
                        .ToDictionaryAsync(x => x.Id, x => x.LineAmount, cancellationToken);

                    model.RecommendedSubtotalAmount = savedItemRows.Sum(x => x.RecommendedAmount > 0m
                        ? x.RecommendedAmount
                        : savedQuoteAmounts.TryGetValue(x.ProcurementVendorQuotationItemId, out var lineAmount)
                            ? lineAmount
                            : 0m);
                }
                else
                {
                    model.RecommendedSubtotalAmount = 0m;
                }
            }
            model.CanEditRecommendation = model.CanEditRecommendation &&
                (savedRecommendation == null || savedRecommendation.Status == ProcurementRecommendationStatusCodes.Draft || savedRecommendation.Status == ProcurementRecommendationStatusCodes.Returned);
            model.RecommendationSelectionComplete = inquiryItems.Count > 0 && inquiryItems.All(x =>
                savedItems.TryGetValue(x.Id, out var allocations) &&
                allocations.Sum(y => y.Quantity) >= x.Quantity);
            model.CanCompleteComparison = canProcessComparison
                && header.Inquiry.Status == ProcurementInquiryStatusCodes.QuotationCompleted
                && savedRecommendation != null;
            var purchaseRequestItemIds = await _db.PurchaseRequestItems.AsNoTracking()
                .Where(x => x.PurchaseRequestId == header.PurchaseRequestId && x.IsActive)
                .Select(x => x.Id)
                .ToListAsync(cancellationToken);

            var allocatedQuantities = await GetAllocatedQuantitiesAsync(header.Inquiry.ProcurementCaseId, cancellationToken);
            var purchaseRequestQuantities = await _db.PurchaseRequestItems.AsNoTracking()
                .Where(x => x.PurchaseRequestId == header.PurchaseRequestId && x.IsActive)
                .Select(x => new { x.Id, x.Quantity })
                .ToListAsync(cancellationToken);

            model.TotalPurchaseRequestItemCount = purchaseRequestQuantities.Count;
            model.ResolvedPurchaseRequestItemCount = purchaseRequestQuantities.Count(item =>
                allocatedQuantities.GetValueOrDefault(item.Id) >= item.Quantity);

            model.CanFinalizeComparison = canProcessComparison
                && header.Inquiry.Status == ProcurementInquiryStatusCodes.ComparisonCompleted
                && header.ProcurementCaseStatus == ProcurementCaseStatusCodes.Comparison
                && savedRecommendation != null
                && model.RecommendationSelectionComplete
                && model.AllPurchaseRequestItemsResolved;
            model.CanCreateNextRound = canProcessComparison
                && header.Inquiry.Status == ProcurementInquiryStatusCodes.ComparisonCompleted
                && header.ProcurementCaseStatus == ProcurementCaseStatusCodes.Comparison
                && savedRecommendation != null
                && model.OutstandingPurchaseRequestItemCount > 0;
            // 紙本採購建議核准已移至案件級採購建議頁；單輪比價頁只保留歷史比價結果。
            model.CanSubmitPaperApproval = false;
            model.CanCompletePaperApproval = false;
            model.CanReturnPaperApproval = false;

            foreach (var item in inquiryItems)
            {
                var row = new ProcurementQuotationComparisonItemViewModel
                {
                    InquiryItemId = item.Id,
                    LineNo = item.LineNo,
                    Description = item.DescriptionSnapshot,
                    Spec = item.SpecSnapshot ?? string.Empty,
                    RequiredQuantity = item.Quantity,
                    Unit = item.UnitSnapshot ?? string.Empty
                };
                if (savedItems.TryGetValue(item.Id, out var savedAllocations))
                {
                    row.ItemReason = savedAllocations.Select(x => x.ItemReason).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? string.Empty;
                    if (savedAllocations.Count == 1)
                        row.SelectedQuotationItemId = savedAllocations[0].ProcurementVendorQuotationItemId;
                }

                foreach (var vendor in vendors)
                {
                    var quoteItem = vendor.QuotationId.HasValue
                        ? quotationItems.FirstOrDefault(x => x.ProcurementVendorQuotationId == vendor.QuotationId && x.ProcurementInquiryItemId == item.Id)
                        : null;
                    var savedAllocation = quoteItem == null || !savedItems.TryGetValue(item.Id, out var itemAllocations)
                        ? null
                        : itemAllocations.FirstOrDefault(x => x.ProcurementVendorQuotationItemId == quoteItem.Id);
                    row.Quotations.Add(new ProcurementQuotationComparisonCellViewModel
                    {
                        InquiryVendorId = vendor.InquiryVendorId,
                        QuotationId = vendor.QuotationId,
                        QuotationItemId = quoteItem?.Id,
                        Quantity = quoteItem?.Quantity,
                        UnitPrice = quoteItem?.UnitPrice,
                        DiscountAmount = quoteItem?.DiscountAmount,
                        LineAmount = quoteItem?.LineAmount,
                        ExpectedDeliveryDate = quoteItem?.ExpectedDeliveryDate,
                        BrandModel = quoteItem?.BrandModel ?? string.Empty,
                        IsSubmitted = vendor.IsSubmitted,
                        IsComplete = vendor.IsSubmitted && quoteItem != null && quoteItem.Quantity > 0 && quoteItem.UnitPrice > 0,
                        AwardQuantity = savedAllocation?.Quantity ?? 0m,
                        AwardAmount = savedAllocation?.RecommendedAmount ?? 0m
                    });
                }

                var comparable = row.Quotations.Where(x => x.IsComplete && x.UnitPrice.HasValue).ToList();
                if (comparable.Count > 0)
                {
                    var lowest = comparable.Min(x => x.UnitPrice!.Value);
                    foreach (var cell in comparable)
                    {
                        cell.IsLowestPrice = cell.UnitPrice == lowest;
                        cell.PriceDifference = cell.UnitPrice - lowest;
                        cell.DifferenceRate = lowest > 0 ? (cell.UnitPrice - lowest) / lowest : 0;
                    }
                }
                model.Items.Add(row);
            }

            // 建議未稅總額已於 RecommendationItem 載入時，直接依其綁定的正式報價品項
            // ProcurementVendorQuotationItem.LineAmount 計算。
            // 這裡不可再由畫面比較 Cell 重新覆寫，因為 Cell 僅代表目前比較表可見報價；
            // 若報價載入順序、歷史輪次或同廠商存在多筆報價造成 Cell 未命中，
            // 會把已正確計算的金額錯誤覆寫成 0。

            return View(model);
        }

        [HttpGet("{inquiryId:int}/report")]
        public async Task<IActionResult> Report(int inquiryId, bool autoPrint = false, CancellationToken cancellationToken = default)
        {
            var detailsResult = await Details(inquiryId, cancellationToken);
            if (detailsResult is not ViewResult viewResult || viewResult.Model is not ProcurementQuotationComparisonViewModel model)
                return detailsResult;

            if (!model.RecommendationId.HasValue)
                return NotFound();

            var header = await (
                from inquiry in _db.ProcurementInquiries.AsNoTracking()
                join procurementCase in _db.ProcurementCases.AsNoTracking() on inquiry.ProcurementCaseId equals procurementCase.Id
                join request in _db.PurchaseRequests.AsNoTracking() on procurementCase.PurchaseRequestId equals request.Id
                where inquiry.Id == inquiryId
                select new
                {
                    request.Id,
                    request.RequestNo,
                    request.RequestDate,
                    request.RequiredDate,
                    request.DeliveryLocation,
                    request.AccountingCode,
                    request.AccountingName,
                    request.ProjectId,
                    request.DepartmentId,
                    request.RequesterId,
                    request.Description,
                    request.Remark
                }).FirstOrDefaultAsync(cancellationToken);
            if (header == null) return NotFound();

            string requesterName = header.RequesterId;
            var requester = await (
                from profile in _db.UserProfiles.AsNoTracking()
                join employee in _db.Employees.AsNoTracking() on profile.EmployeeId equals employee.Id into employeeGroup
                from employee in employeeGroup.DefaultIfEmpty()
                where profile.UserId == header.RequesterId
                select new { profile.DisplayNameOverride, EmployeeName = employee == null ? null : employee.DisplayName }
            ).FirstOrDefaultAsync(cancellationToken);
            if (requester != null) requesterName = requester.DisplayNameOverride ?? requester.EmployeeName ?? requesterName;

            string projectText = string.Empty;
            if (header.ProjectId.HasValue)
            {
                projectText = await _db.Projects.AsNoTracking().Where(x => x.Id == header.ProjectId.Value)
                    .Select(x => x.ProjectNo + " " + x.ProjectNameCN).FirstOrDefaultAsync(cancellationToken) ?? string.Empty;
            }
            string departmentText = string.Empty;
            if (header.DepartmentId.HasValue)
            {
                departmentText = await _db.Departments.AsNoTracking().Where(x => x.Id == header.DepartmentId.Value)
                    .Select(x => x.DepartmentCode + " " + x.DepartmentName).FirstOrDefaultAsync(cancellationToken) ?? string.Empty;
            }

            ViewData["AutoPrint"] = autoPrint;
            ViewData["PrintTimestamp"] = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8));
            ViewData["RequestNo"] = header.RequestNo;
            ViewData["RequestDate"] = header.RequestDate;
            ViewData["RequiredDate"] = header.RequiredDate;
            ViewData["DeliveryLocation"] = header.DeliveryLocation ?? string.Empty;
            ViewData["AccountingText"] = $"{header.AccountingCode} {header.AccountingName}".Trim();
            ViewData["ProjectText"] = projectText;
            ViewData["DepartmentText"] = departmentText;
            ViewData["RequesterName"] = requesterName;
            ViewData["RequestNote"] = string.Join("　", new[] { header.Description, header.Remark }.Where(x => !string.IsNullOrWhiteSpace(x)));
            return View("Report", model);
        }

        [HttpPost("{inquiryId:int}/recommendation")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> SaveRecommendation(
            int inquiryId,
            SaveProcurementRecommendationViewModel input,
            CancellationToken cancellationToken)
        {
            if (inquiryId != input.InquiryId) return BadRequest();

            var inquiry = await _db.ProcurementInquiries
                .FirstOrDefaultAsync(x => x.Id == inquiryId && x.IsActive, cancellationToken);
            if (inquiry == null) return NotFound();

            var latestInquiryId = await _db.ProcurementInquiries.AsNoTracking()
                .Where(x => x.ProcurementCaseId == inquiry.ProcurementCaseId && x.IsActive)
                .OrderByDescending(x => x.RoundNo).ThenByDescending(x => x.Id)
                .Select(x => x.Id).FirstAsync(cancellationToken);
            if (latestInquiryId != inquiryId)
            {
                TempData["ErrorMessage"] = "舊詢價輪次僅供查閱，請在最新輪次進行比價。";
                return RedirectToAction(nameof(Details), new { inquiryId });
            }

            var procurementCaseStatus = await _db.ProcurementCases.AsNoTracking()
                .Where(x => x.Id == inquiry.ProcurementCaseId && x.IsActive)
                .Select(x => x.Status)
                .FirstOrDefaultAsync(cancellationToken);
            var canSaveComparison = inquiry.Status == ProcurementInquiryStatusCodes.QuotationCompleted
                || procurementCaseStatus == ProcurementCaseStatusCodes.Proposal;
            if (!canSaveComparison)
            {
                TempData["ErrorMessage"] = inquiry.Status == ProcurementInquiryStatusCodes.ComparisonCompleted
                    ? "本輪比價已完成；如需修改，請先不要定案並重新開放本輪比價。"
                    : "本輪報價尚未完成，暫時無法儲存比價結果。";
                return RedirectToAction(nameof(Details), new { inquiryId });
            }

            var inquiryItems = await _db.ProcurementInquiryItems
                .Where(x => x.ProcurementInquiryId == inquiryId && x.IsActive)
                .ToListAsync(cancellationToken);

            // 比價草稿允許同一請購品項拆分給多家廠商；未分配完的數量可留到下一輪。
            var inputItems = (input.Items ?? new List<SaveProcurementRecommendationItemViewModel>())
                .Where(x => x.InquiryItemId > 0)
                .ToList();
            if (inputItems.Any(x => inquiryItems.All(item => item.Id != x.InquiryItemId)) ||
                inputItems.Select(x => x.InquiryItemId).Distinct().Count() != inputItems.Count)
            {
                TempData["ErrorMessage"] = "比價草稿包含無效或重複的詢價品項，請重新整理後再儲存。";
                return RedirectToAction(nameof(Details), new { inquiryId });
            }

            var selectedAllocations = inputItems
                .SelectMany(item => (item.Allocations ?? new List<SaveProcurementRecommendationAllocationViewModel>())
                    .Where(allocation => allocation.QuotationItemId > 0 && allocation.Quantity > 0m)
                    .Select(allocation => new { item.InquiryItemId, item.ItemReason, allocation.QuotationItemId, allocation.Quantity }))
                .ToList();

            if (selectedAllocations
                .GroupBy(x => new { x.InquiryItemId, x.QuotationItemId })
                .Any(group => group.Count() > 1))
            {
                TempData["ErrorMessage"] = "同一品項不可重複分配相同廠商報價。";
                return RedirectToAction(nameof(Details), new { inquiryId });
            }

            foreach (var group in selectedAllocations.GroupBy(x => x.InquiryItemId))
            {
                var inquiryItem = inquiryItems.Single(x => x.Id == group.Key);
                if (group.Sum(x => x.Quantity) > inquiryItem.Quantity)
                {
                    TempData["ErrorMessage"] = $"品項 {inquiryItem.LineNo} 的採購分配數量不可超過本輪需求數量 {inquiryItem.Quantity:N2}。";
                    return RedirectToAction(nameof(Details), new { inquiryId });
                }
            }

            var quotationItemIds = selectedAllocations.Select(x => x.QuotationItemId).Distinct().ToList();
            var choices = await (
                from quoteItem in _db.ProcurementVendorQuotationItems
                join quote in _db.ProcurementVendorQuotations on quoteItem.ProcurementVendorQuotationId equals quote.Id
                join inquiryVendor in _db.ProcurementInquiryVendors on quote.ProcurementInquiryVendorId equals inquiryVendor.Id
                where quotationItemIds.Contains(quoteItem.Id)
                    && quoteItem.IsActive && quote.IsActive && inquiryVendor.IsActive
                    && quote.Status == ProcurementVendorQuotationStatusCodes.Submitted
                    && inquiryVendor.ProcurementInquiryId == inquiryId
                select new { QuoteItem = quoteItem, Quote = quote, InquiryVendor = inquiryVendor })
                .ToListAsync(cancellationToken);

            if (choices.Count != quotationItemIds.Count ||
                selectedAllocations.Any(x => choices.All(c => c.QuoteItem.Id != x.QuotationItemId ||
                                                           c.QuoteItem.ProcurementInquiryItemId != x.InquiryItemId)))
            {
                TempData["ErrorMessage"] = "選取的報價已失效或不屬於本詢價輪次，請重新選擇。";
                return RedirectToAction(nameof(Details), new { inquiryId });
            }

            if (selectedAllocations.Any(x =>
            {
                var choice = choices.First(c => c.QuoteItem.Id == x.QuotationItemId);
                return x.Quantity > choice.QuoteItem.Quantity;
            }))
            {
                TempData["ErrorMessage"] = "採購分配數量不可超過廠商正式報價數量。";
                return RedirectToAction(nameof(Details), new { inquiryId });
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var now = DateTime.UtcNow;
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            var recommendation = await _db.ProcurementRecommendations
                .FirstOrDefaultAsync(x => x.ProcurementInquiryId == inquiryId, cancellationToken);
            if (recommendation != null && recommendation.Status != ProcurementRecommendationStatusCodes.Draft && recommendation.Status != ProcurementRecommendationStatusCodes.Returned)
            {
                await transaction.RollbackAsync(cancellationToken);
                TempData["ErrorMessage"] = "採購建議已送核定或已完成核定，無法再修改草稿。";
                return RedirectToAction(nameof(Details), new { inquiryId });
            }
            if (recommendation == null)
            {
                recommendation = new ProcurementRecommendation
                {
                    ProcurementCaseId = inquiry.ProcurementCaseId,
                    ProcurementInquiryId = inquiryId,
                    CreatedById = userId,
                    CreatedAt = now
                };
                _db.ProcurementRecommendations.Add(recommendation);
                await _db.SaveChangesAsync(cancellationToken);
            }
            else
            {
                var oldItems = await _db.ProcurementRecommendationItems
                    .Where(x => x.ProcurementRecommendationId == recommendation.Id)
                    .ToListAsync(cancellationToken);
                _db.ProcurementRecommendationItems.RemoveRange(oldItems);
            }

            recommendation.Status = ProcurementRecommendationStatusCodes.Draft;
            recommendation.PaperSubmittedById = null;
            recommendation.PaperSubmittedAt = null;
            recommendation.ApprovedById = null;
            recommendation.ApprovedAt = null;
            recommendation.ReturnedById = null;
            recommendation.ReturnedAt = null;
            recommendation.ReturnReason = null;
            recommendation.SelectionReason = input.SelectionReason?.Trim();
            recommendation.ProcurementComment = input.ProcurementComment?.Trim();
            recommendation.CurrencyCode = inquiry.CurrencyCode;
            recommendation.IsActive = true;
            recommendation.UpdatedById = userId;
            recommendation.UpdatedAt = now;

            decimal subtotal = 0;
            foreach (var allocation in selectedAllocations)
            {
                var inquiryItem = inquiryItems.Single(x => x.Id == allocation.InquiryItemId);
                var choice = choices.Single(x => x.QuoteItem.Id == allocation.QuotationItemId);
                // 拆分採購時依正式報價品項的實際未稅 LineAmount 按報價數量比例分攤，
                // 保留既有品項折讓的計算結果，不重新猜測折讓公式。
                var amount = choice.QuoteItem.Quantity > 0m
                    ? Math.Round(choice.QuoteItem.LineAmount * allocation.Quantity / choice.QuoteItem.Quantity, 4, MidpointRounding.AwayFromZero)
                    : 0m;
                subtotal += amount;
                _db.ProcurementRecommendationItems.Add(new ProcurementRecommendationItem
                {
                    ProcurementRecommendationId = recommendation.Id,
                    ProcurementInquiryItemId = inquiryItem.Id,
                    ProcurementInquiryVendorId = choice.InquiryVendor.Id,
                    ProcurementVendorQuotationId = choice.Quote.Id,
                    ProcurementVendorQuotationItemId = choice.QuoteItem.Id,
                    VendorCodeSnapshot = choice.InquiryVendor.VendorCodeSnapshot ?? string.Empty,
                    VendorNameSnapshot = choice.InquiryVendor.VendorNameSnapshot,
                    DescriptionSnapshot = inquiryItem.DescriptionSnapshot,
                    SpecSnapshot = inquiryItem.SpecSnapshot,
                    Quantity = allocation.Quantity,
                    UnitSnapshot = inquiryItem.UnitSnapshot,
                    RecommendedUnitPrice = choice.QuoteItem.UnitPrice,
                    RecommendedAmount = amount,
                    ItemReason = allocation.ItemReason?.Trim()
                });
            }
            recommendation.RecommendedSubtotalAmount = subtotal;
            var procurementCase = await _db.ProcurementCases.FirstAsync(x => x.Id == inquiry.ProcurementCaseId, cancellationToken);
            var oldCaseStatus = procurementCase.Status;
            if (procurementCase.Status == ProcurementCaseStatusCodes.Quotation)
                procurementCase.Status = ProcurementCaseStatusCodes.Comparison;
            procurementCase.UpdatedById = userId;
            procurementCase.UpdatedAt = now;
            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROCUREMENT_CASE", DocId = procurementCase.Id, OldStatus = oldCaseStatus, NewStatus = procurementCase.Status,
                Action = "SaveComparisonDraft", StepName = "比價 / 議價", ChangedById = userId, ChangedAt = now, Remark = $"儲存第 {inquiry.RoundNo} 輪比價草稿。"
            });
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            TempData["SuccessMessage"] = procurementCase.Status == ProcurementCaseStatusCodes.Proposal
                ? "採購建議草稿已儲存。"
                : "本輪比價草稿已儲存。";
            return RedirectToAction(nameof(Details), new { inquiryId });
        }

        [HttpPost("{inquiryId:int}/complete-comparison")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> CompleteComparison(int inquiryId, CancellationToken cancellationToken)
        {
            var inquiry = await _db.ProcurementInquiries
                .FirstOrDefaultAsync(x => x.Id == inquiryId && x.IsActive, cancellationToken);
            if (inquiry == null) return NotFound();

            var latestInquiryId = await _db.ProcurementInquiries.AsNoTracking()
                .Where(x => x.ProcurementCaseId == inquiry.ProcurementCaseId && x.IsActive)
                .OrderByDescending(x => x.RoundNo).ThenByDescending(x => x.Id)
                .Select(x => x.Id).FirstAsync(cancellationToken);
            if (latestInquiryId != inquiryId || inquiry.Status != ProcurementInquiryStatusCodes.QuotationCompleted)
            {
                TempData["ErrorMessage"] = "只有最新且已完成報價的詢價輪次可以完成比價。";
                return RedirectToAction(nameof(Details), new { inquiryId });
            }

            var recommendation = await _db.ProcurementRecommendations
                .FirstOrDefaultAsync(x => x.ProcurementInquiryId == inquiryId && x.IsActive, cancellationToken);
            if (recommendation == null)
            {
                TempData["ErrorMessage"] = "請先儲存本輪比價結果。";
                return RedirectToAction(nameof(Details), new { inquiryId });
            }
            var itemCount = await _db.ProcurementInquiryItems.CountAsync(x => x.ProcurementInquiryId == inquiryId && x.IsActive, cancellationToken);
            if (itemCount == 0)
            {
                TempData["ErrorMessage"] = "本輪沒有可比價的詢價品項，無法完成本輪比價。";
                return RedirectToAction(nameof(Details), new { inquiryId });
            }

            // 未選商的品項視為本輪未定案，保留給下一輪詢價；已選商品項則形成此輪採購決策快照。
            // 完成本輪比價前同步快照金額，避免 Recommendation 主檔小計與已採用報價品項不同步。
            await NormalizeRecommendationSnapshotAsync(recommendation, cancellationToken);

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var now = DateTime.UtcNow;
            inquiry.Status = ProcurementInquiryStatusCodes.ComparisonCompleted;
            inquiry.UpdatedById = userId;
            inquiry.UpdatedAt = now;
            var procurementCase = await _db.ProcurementCases.FirstAsync(x => x.Id == inquiry.ProcurementCaseId, cancellationToken);
            var oldCaseStatus = procurementCase.Status;
            procurementCase.Status = ProcurementCaseStatusCodes.Comparison;
            procurementCase.UpdatedById = userId;
            procurementCase.UpdatedAt = now;
            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROCUREMENT_CASE", DocId = procurementCase.Id, OldStatus = oldCaseStatus, NewStatus = procurementCase.Status,
                Action = "CompleteComparison", StepName = "完成本輪比價", ChangedById = userId, ChangedAt = now,
                Remark = $"第 {inquiry.RoundNo} 輪詢價 {inquiry.InquiryNo} 已完成比價；可建立下一輪詢價，待全案品項均完成採購決策後可確定採購結果。"
            });
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = "本輪比價已完成。可建立下一輪詢價；全案品項均完成採購決策後可確定採購結果。";
            return RedirectToAction(nameof(Details), new { inquiryId });
        }

        [HttpPost("Case/{procurementCaseId:int}/finalize-procurement-result")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> FinalizeProcurementResult(int procurementCaseId, CancellationToken cancellationToken)
        {
            var procurementCase = await _db.ProcurementCases
                .FirstOrDefaultAsync(x => x.Id == procurementCaseId && x.IsActive, cancellationToken);
            if (procurementCase == null) return NotFound();

            if (procurementCase.Status != ProcurementCaseStatusCodes.Comparison)
            {
                TempData["ErrorMessage"] = "目前案件狀態不能確定採購結果。";
                return RedirectToAction(nameof(Index), new { procurementCaseId });
            }

            var latestInquiry = await _db.ProcurementInquiries.AsNoTracking()
                .Where(x => x.ProcurementCaseId == procurementCaseId && x.IsActive)
                .OrderByDescending(x => x.RoundNo).ThenByDescending(x => x.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (latestInquiry == null || latestInquiry.Status != ProcurementInquiryStatusCodes.ComparisonCompleted)
            {
                TempData["ErrorMessage"] = "請先完成最新一輪比價，再確定採購結果。";
                return RedirectToAction(nameof(Index), new { procurementCaseId });
            }

            var purchaseRequestItems = await _db.PurchaseRequestItems.AsNoTracking()
                .Where(x => x.PurchaseRequestId == procurementCase.PurchaseRequestId && x.IsActive)
                .Select(x => new { x.Id, x.Quantity })
                .ToListAsync(cancellationToken);
            if (purchaseRequestItems.Count == 0)
            {
                TempData["ErrorMessage"] = "請購單沒有可確認的有效品項，無法確定採購結果。";
                return RedirectToAction(nameof(Index), new { procurementCaseId });
            }

            var allocatedQuantities = await GetAllocatedQuantitiesAsync(procurementCaseId, cancellationToken);
            var unresolvedItemCount = purchaseRequestItems.Count(item =>
                allocatedQuantities.GetValueOrDefault(item.Id) < item.Quantity);
            if (unresolvedItemCount > 0)
            {
                TempData["ErrorMessage"] = $"尚有 {unresolvedItemCount} 項請購品項的採購數量尚未完整分配，不能確定採購結果。";
                return RedirectToAction(nameof(Index), new { procurementCaseId });
            }

            var finalItems = await GetFinalResultItemsAsync(procurementCaseId, procurementCase.PurchaseRequestId, cancellationToken);
            if (finalItems.Count == 0)
            {
                TempData["ErrorMessage"] = "全案採購結果彙整不完整，無法建立案件級採購建議。";
                return RedirectToAction(nameof(Index), new { procurementCaseId });
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var now = DateTime.UtcNow;
            var caseRecommendation = await _db.ProcurementCaseRecommendations
                .FirstOrDefaultAsync(x => x.ProcurementCaseId == procurementCaseId && x.IsActive, cancellationToken);
            if (caseRecommendation == null)
            {
                caseRecommendation = new ProcurementCaseRecommendation
                {
                    ProcurementCaseId = procurementCaseId,
                    Status = ProcurementRecommendationStatusCodes.Draft,
                    RecommendationSummary = null,
                    ProcurementComment = null,
                    RecommendedSubtotalAmount = finalItems.Sum(x => x.RecommendedAmount),
                    CurrencyCode = "TWD",
                    IsActive = true,
                    CreatedById = userId,
                    CreatedAt = now
                };
                _db.ProcurementCaseRecommendations.Add(caseRecommendation);
            }
            else
            {
                caseRecommendation.RecommendedSubtotalAmount = finalItems.Sum(x => x.RecommendedAmount);
                caseRecommendation.UpdatedById = userId;
                caseRecommendation.UpdatedAt = now;
            }

            var oldCaseStatus = procurementCase.Status;
            procurementCase.Status = ProcurementCaseStatusCodes.Proposal;
            procurementCase.UpdatedById = userId;
            procurementCase.UpdatedAt = now;
            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROCUREMENT_CASE",
                DocId = procurementCase.Id,
                OldStatus = oldCaseStatus,
                NewStatus = procurementCase.Status,
                Action = "FinalizeComparison",
                StepName = "確定採購結果",
                ChangedById = userId,
                ChangedAt = now,
                Remark = $"第 {latestInquiry.RoundNo} 輪比價完成後，於比價紀錄確認全案採購結果並建立案件級採購建議。"
            });
            await _db.SaveChangesAsync(cancellationToken);

            TempData["SuccessMessage"] = "採購結果已確認，已建立案件級採購建議。";
            return RedirectToAction(nameof(Recommendation), new { procurementCaseId });
        }

        [HttpPost("{inquiryId:int}/finalize-comparison")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> FinalizeComparison(int inquiryId, CancellationToken cancellationToken)
        {
            var procurementCaseId = await _db.ProcurementInquiries.AsNoTracking()
                .Where(x => x.Id == inquiryId && x.IsActive)
                .Select(x => (int?)x.ProcurementCaseId)
                .FirstOrDefaultAsync(cancellationToken);
            if (!procurementCaseId.HasValue) return NotFound();

            TempData["ErrorMessage"] = "確定採購結果已移至比價紀錄頁面，請由案件層級確認全案採購結果。";
            return RedirectToAction(nameof(Index), new { procurementCaseId = procurementCaseId.Value });
        }

        private async Task<bool> CanProcessProcurementCaseAsync(int procurementCaseId, CancellationToken cancellationToken)
        {
            var row = await _db.ProcurementCases.AsNoTracking()
                .Where(x => x.Id == procurementCaseId && x.IsActive)
                .Select(x => new { x.BuyerUserId })
                .FirstOrDefaultAsync(cancellationToken);
            if (row == null) return false;

            var canProcessPermission = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ProcessProcurementCases)).Succeeded;
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return canProcessPermission &&
                (User.IsInRole("SYSTEM_ADMINISTRATOR") ||
                 (!string.IsNullOrWhiteSpace(userId) && string.Equals(userId, row.BuyerUserId, StringComparison.OrdinalIgnoreCase)));
        }

        private async Task<List<ProcurementFinalResultItemViewModel>> GetFinalResultItemsAsync(int procurementCaseId, int purchaseRequestId, CancellationToken cancellationToken)
        {
            var purchaseRequestItems = await _db.PurchaseRequestItems.AsNoTracking()
                .Where(x => x.PurchaseRequestId == purchaseRequestId && x.IsActive)
                .Select(x => new { x.Id, x.LineNo, x.Description, x.Unit })
                .ToListAsync(cancellationToken);

            var decisionRows = await (
                from recommendationItem in _db.ProcurementRecommendationItems.AsNoTracking()
                join recommendation in _db.ProcurementRecommendations.AsNoTracking()
                    on recommendationItem.ProcurementRecommendationId equals recommendation.Id
                join inquiryItem in _db.ProcurementInquiryItems.AsNoTracking()
                    on recommendationItem.ProcurementInquiryItemId equals inquiryItem.Id
                join inquiry in _db.ProcurementInquiries.AsNoTracking()
                    on inquiryItem.ProcurementInquiryId equals inquiry.Id
                where recommendation.ProcurementCaseId == procurementCaseId
                      && recommendation.IsActive
                      && inquiryItem.IsActive
                      && inquiry.IsActive
                      && (inquiry.Status == ProcurementInquiryStatusCodes.ComparisonCompleted || inquiry.Status == ProcurementInquiryStatusCodes.Closed)
                select new
                {
                    inquiryItem.PurchaseRequestItemId,
                    inquiry.RoundNo,
                    inquiry.InquiryNo,
                    recommendationItem.VendorNameSnapshot,
                    recommendationItem.Quantity,
                    recommendationItem.UnitSnapshot,
                    recommendationItem.RecommendedUnitPrice,
                    recommendationItem.RecommendedAmount,
                    RecommendationItemId = recommendationItem.Id
                }).ToListAsync(cancellationToken);

            return decisionRows
                .Join(purchaseRequestItems,
                    decision => decision.PurchaseRequestItemId,
                    item => item.Id,
                    (decision, item) => new ProcurementFinalResultItemViewModel
                    {
                        PurchaseRequestItemId = item.Id,
                        LineNo = item.LineNo,
                        Description = item.Description,
                        RoundNo = decision.RoundNo,
                        InquiryNo = decision.InquiryNo,
                        VendorName = decision.VendorNameSnapshot,
                        Quantity = decision.Quantity,
                        Unit = decision.UnitSnapshot ?? item.Unit ?? string.Empty,
                        RecommendedUnitPrice = decision.RecommendedUnitPrice,
                        RecommendedAmount = decision.RecommendedAmount
                    })
                .OrderBy(x => x.LineNo)
                .ThenBy(x => x.RoundNo)
                .ThenBy(x => x.VendorName)
                .ToList();
        }

        private async Task<Dictionary<int, decimal>> GetAllocatedQuantitiesAsync(int procurementCaseId, CancellationToken cancellationToken)
        {
            var rows = await (
                from recommendationItem in _db.ProcurementRecommendationItems.AsNoTracking()
                join recommendation in _db.ProcurementRecommendations.AsNoTracking()
                    on recommendationItem.ProcurementRecommendationId equals recommendation.Id
                join inquiryItem in _db.ProcurementInquiryItems.AsNoTracking()
                    on recommendationItem.ProcurementInquiryItemId equals inquiryItem.Id
                join inquiry in _db.ProcurementInquiries.AsNoTracking()
                    on inquiryItem.ProcurementInquiryId equals inquiry.Id
                where recommendation.ProcurementCaseId == procurementCaseId
                      && recommendation.IsActive
                      && inquiryItem.IsActive
                      && inquiry.IsActive
                      && (inquiry.Status == ProcurementInquiryStatusCodes.ComparisonCompleted || inquiry.Status == ProcurementInquiryStatusCodes.Closed)
                select new { inquiryItem.PurchaseRequestItemId, recommendationItem.Quantity })
                .ToListAsync(cancellationToken);

            return rows.GroupBy(x => x.PurchaseRequestItemId)
                .ToDictionary(x => x.Key, x => x.Sum(y => y.Quantity));
        }

        private async Task<bool> AreAllPurchaseRequestItemsAllocatedAsync(int procurementCaseId, int purchaseRequestId, CancellationToken cancellationToken)
        {
            var items = await _db.PurchaseRequestItems.AsNoTracking()
                .Where(x => x.PurchaseRequestId == purchaseRequestId && x.IsActive)
                .Select(x => new { x.Id, x.Quantity })
                .ToListAsync(cancellationToken);
            if (items.Count == 0) return false;

            var allocated = await GetAllocatedQuantitiesAsync(procurementCaseId, cancellationToken);
            return items.All(item => allocated.GetValueOrDefault(item.Id) >= item.Quantity);
        }

        private async Task<bool> NormalizeRecommendationSnapshotAsync(ProcurementRecommendation recommendation, CancellationToken cancellationToken)
        {
            var items = await _db.ProcurementRecommendationItems
                .Where(x => x.ProcurementRecommendationId == recommendation.Id)
                .ToListAsync(cancellationToken);
            if (items.Count == 0) return false;

            var quoteItemIds = items.Select(x => x.ProcurementVendorQuotationItemId).Distinct().ToList();
            var quoteItems = await _db.ProcurementVendorQuotationItems
                .Where(x => quoteItemIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, cancellationToken);

            decimal subtotal = 0m;
            foreach (var item in items)
            {
                if (item.RecommendedAmount == 0m && quoteItems.TryGetValue(item.ProcurementVendorQuotationItemId, out var quoteItem))
                {
                    item.RecommendedUnitPrice = quoteItem.UnitPrice;
                    item.RecommendedAmount = quoteItem.Quantity > 0m
                        ? Math.Round(quoteItem.LineAmount * item.Quantity / quoteItem.Quantity, 4, MidpointRounding.AwayFromZero)
                        : 0m;
                }
                subtotal += item.RecommendedAmount;
            }

            recommendation.RecommendedSubtotalAmount = subtotal;
            return true;
        }

        [HttpPost("{inquiryId:int}/recommendation/submit-paper-approval")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> SubmitPaperApproval(int inquiryId, CancellationToken cancellationToken)
        {
            var procurementCaseId = await _db.ProcurementInquiries.AsNoTracking()
                .Where(x => x.Id == inquiryId && x.IsActive)
                .Select(x => (int?)x.ProcurementCaseId)
                .FirstOrDefaultAsync(cancellationToken);
            if (!procurementCaseId.HasValue) return NotFound();
            TempData["ErrorMessage"] = "採購建議核准已移至案件級採購建議頁面。";
            return RedirectToAction(nameof(Recommendation), new { procurementCaseId = procurementCaseId.Value });
        }

        [HttpPost("{inquiryId:int}/recommendation/return-paper-approval")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> ReturnPaperApproval(int inquiryId, string? returnReason, CancellationToken cancellationToken)
        {
            var procurementCaseId = await _db.ProcurementInquiries.AsNoTracking()
                .Where(x => x.Id == inquiryId && x.IsActive)
                .Select(x => (int?)x.ProcurementCaseId)
                .FirstOrDefaultAsync(cancellationToken);
            if (!procurementCaseId.HasValue) return NotFound();
            TempData["ErrorMessage"] = "採購建議核准已移至案件級採購建議頁面。";
            return RedirectToAction(nameof(Recommendation), new { procurementCaseId = procurementCaseId.Value });
        }

        [HttpPost("{inquiryId:int}/recommendation/complete-paper-approval")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = ProjectPermissionCodes.ProcessProcurementCases)]
        public async Task<IActionResult> CompletePaperApproval(int inquiryId, CancellationToken cancellationToken)
        {
            var procurementCaseId = await _db.ProcurementInquiries.AsNoTracking()
                .Where(x => x.Id == inquiryId && x.IsActive)
                .Select(x => (int?)x.ProcurementCaseId)
                .FirstOrDefaultAsync(cancellationToken);
            if (!procurementCaseId.HasValue) return NotFound();
            TempData["ErrorMessage"] = "採購建議核准已移至案件級採購建議頁面。";
            return RedirectToAction(nameof(Recommendation), new { procurementCaseId = procurementCaseId.Value });
        }
    }
}
