using System.Data;
using System.Security.Claims;
using GTec.Application.Procurement.PR;
using GTec.Domain.Authorization;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Procurement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Procurement.Controllers
{
    [Area("Procurement")]
    [Route("Procurement/Inquiries")]
    [Authorize(Policy = ProjectPermissionCodes.ViewProcurementCases)]
    public class ProcurementInquiriesController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IAuthorizationService _authorizationService;

        public ProcurementInquiriesController(ApplicationDbContext db, IAuthorizationService authorizationService)
        {
            _db = db;
            _authorizationService = authorizationService;
        }

        [HttpGet("Case/{procurementCaseId:int}")]
        public async Task<IActionResult> Index(int procurementCaseId, CancellationToken cancellationToken)
        {
            var caseModel = await BuildCaseModelAsync(procurementCaseId, cancellationToken);
            if (caseModel == null)
            {
                TempData["ErrorMessage"] = "找不到指定的採購案件。";
                return RedirectToAction("Index", "ProcurementCases", new { area = "Procurement" });
            }

            var rows = await _db.ProcurementInquiries.AsNoTracking()
                .Where(x => x.ProcurementCaseId == procurementCaseId && x.IsActive)
                .OrderByDescending(x => x.RoundNo)
                .Select(x => new ProcurementInquiryListItemViewModel
                {
                    Id = x.Id,
                    InquiryNo = x.InquiryNo,
                    RoundNo = x.RoundNo,
                    Status = x.Status,
                    InquiryDate = x.InquiryDate,
                    QuoteDueDate = x.QuoteDueDate,
                    CurrencyCode = x.CurrencyCode,
                    TaxModeCode = x.TaxModeCode,
                    Subject = x.Subject,
                    VendorCount = _db.ProcurementInquiryVendors.Count(v => v.ProcurementInquiryId == x.Id && v.IsActive),
                    ItemCount = _db.ProcurementInquiryItems.Count(i => i.ProcurementInquiryId == x.Id && i.IsActive),
                    CreatedAt = x.CreatedAt
                })
                .ToListAsync(cancellationToken);

            var latestRoundNo = rows.Count > 0 ? rows.Max(x => x.RoundNo) : 0;
            foreach (var row in rows)
            {
                row.StatusDisplayName = ProcurementInquiryStatusCodes.GetDisplayName(row.Status);
                row.TaxModeDisplayName = ProcurementInquiryTaxModes.GetDisplayName(row.TaxModeCode);

                if (caseModel.CanProcess
                    && row.Status == ProcurementInquiryStatusCodes.Draft
                    && row.RoundNo == latestRoundNo)
                {
                    var inquiryVendorIds = await _db.ProcurementInquiryVendors.AsNoTracking()
                        .Where(x => x.ProcurementInquiryId == row.Id && x.IsActive)
                        .Select(x => x.Id)
                        .ToListAsync(cancellationToken);
                    var hasQuotation = await _db.ProcurementVendorQuotations.AsNoTracking()
                        .AnyAsync(x => inquiryVendorIds.Contains(x.ProcurementInquiryVendorId) && x.IsActive, cancellationToken);
                    var hasRecommendation = await _db.ProcurementRecommendations.AsNoTracking()
                        .AnyAsync(x => x.ProcurementInquiryId == row.Id && x.IsActive, cancellationToken);
                    row.CanDeleteDraft = !hasQuotation && !hasRecommendation;
                }
            }

            return View(new ProcurementInquiryIndexViewModel { Case = caseModel, Items = rows });
        }

        [HttpGet("Create/{procurementCaseId:int}")]
        public async Task<IActionResult> Create(int procurementCaseId, CancellationToken cancellationToken)
        {
            var caseModel = await BuildCaseModelAsync(procurementCaseId, cancellationToken);
            if (caseModel == null)
            {
                TempData["ErrorMessage"] = "找不到指定的採購案件。";
                return RedirectToAction("Index", "ProcurementCases", new { area = "Procurement" });
            }
            if (!caseModel.CanProcess) return Forbid();

            var nextRoundAllowed = await CanCreateNextRoundAsync(procurementCaseId, cancellationToken);
            if (!nextRoundAllowed.Allowed)
            {
                TempData["ErrorMessage"] = nextRoundAllowed.Message;
                return RedirectToAction(nameof(Index), new { procurementCaseId });
            }

            var nextRound = (await _db.ProcurementInquiries.AsNoTracking()
                .Where(x => x.ProcurementCaseId == procurementCaseId)
                .MaxAsync(x => (int?)x.RoundNo, cancellationToken) ?? 0) + 1;

            var model = new ProcurementInquiryEditViewModel
            {
                ProcurementCaseId = procurementCaseId,
                RoundNo = nextRound,
                InquiryDate = DateTime.Today,
                QuoteDueDate = DateTime.Today.AddDays(7),
                CurrencyCode = "TWD",
                TaxModeCode = ProcurementInquiryTaxModes.Exclusive,
                Subject = $"{caseModel.PurchaseRequestNo} 採購詢價",
                Case = caseModel
            };
            await FillEditOptionsAsync(model, true, cancellationToken);
            return View(model);
        }

        [HttpPost("Create/{procurementCaseId:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int procurementCaseId, ProcurementInquiryEditViewModel model, CancellationToken cancellationToken)
        {
            model.ProcurementCaseId = procurementCaseId;
            var caseModel = await BuildCaseModelAsync(procurementCaseId, cancellationToken);
            if (caseModel == null) return NotFound();
            if (!caseModel.CanProcess) return Forbid();
            model.Case = caseModel;

            var nextRoundAllowed = await CanCreateNextRoundAsync(procurementCaseId, cancellationToken);
            if (!nextRoundAllowed.Allowed)
            {
                TempData["ErrorMessage"] = nextRoundAllowed.Message;
                return RedirectToAction(nameof(Index), new { procurementCaseId });
            }

            NormalizeAndValidate(model);
            var resolvedItemIds = await GetResolvedPurchaseRequestItemIdsAsync(procurementCaseId, cancellationToken);
            if (model.SelectedItemIds.Any(id => resolvedItemIds.Contains(id)))
                ModelState.AddModelError(nameof(model.SelectedItemIds), "已完成採購決策的品項不可再次加入詢價。");
            var source = await LoadSourceAsync(procurementCaseId, model.SelectedVendorIds, model.SelectedItemIds, cancellationToken);
            ValidateSource(model, source);

            if (!ModelState.IsValid)
            {
                await FillEditOptionsAsync(model, false, cancellationToken);
                return View(model);
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(currentUserId)) return Challenge();

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var procurementCase = await _db.ProcurementCases
                .FirstAsync(x => x.Id == procurementCaseId && x.IsActive, cancellationToken);
            var nextRound = (await _db.ProcurementInquiries
                .Where(x => x.ProcurementCaseId == procurementCaseId)
                .MaxAsync(x => (int?)x.RoundNo, cancellationToken) ?? 0) + 1;
            var now = DateTime.UtcNow;
            var inquiry = new ProcurementInquiry
            {
                ProcurementCaseId = procurementCaseId,
                InquiryNo = BuildInquiryNo(procurementCase.ProcurementNo, nextRound),
                RoundNo = nextRound,
                Status = ProcurementInquiryStatusCodes.Draft,
                InquiryDate = model.InquiryDate.Date,
                QuoteDueDate = model.QuoteDueDate?.Date,
                CurrencyCode = model.CurrencyCode,
                TaxModeCode = model.TaxModeCode,
                Subject = NullIfWhiteSpace(model.Subject),
                ContactUserId = currentUserId,
                Description = NullIfWhiteSpace(model.Description),
                Remark = NullIfWhiteSpace(model.Remark),
                CreatedById = currentUserId,
                CreatedAt = now,
                IsActive = true
            };
            _db.ProcurementInquiries.Add(inquiry);
            await _db.SaveChangesAsync(cancellationToken);

            AddInquiryChildren(inquiry.Id, source, now);

            var oldCaseStatus = procurementCase.Status;
            if (procurementCase.Status == ProcurementCaseStatusCodes.Open)
            {
                procurementCase.Status = ProcurementCaseStatusCodes.Quotation;
                procurementCase.UpdatedById = currentUserId;
                procurementCase.UpdatedAt = now;
            }

            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROCUREMENT_CASE",
                DocId = procurementCase.Id,
                OldStatus = oldCaseStatus,
                NewStatus = procurementCase.Status,
                Action = "CreateInquiry",
                StepName = "建立詢價",
                ChangedById = currentUserId,
                ChangedAt = now,
                Remark = $"建立第 {nextRound} 輪詢價：{inquiry.InquiryNo}；詢價廠商 {source.Vendors.Count} 家，品項 {source.Items.Count} 項。"
            });

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TempData["SuccessMessage"] = $"詢價單 {inquiry.InquiryNo} 已建立。";
            return RedirectToAction(nameof(Details), new { id = inquiry.Id });
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var inquiry = await _db.ProcurementInquiries.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (inquiry == null)
            {
                TempData["ErrorMessage"] = "找不到指定的詢價單。";
                return RedirectToAction("Index", "ProcurementCases", new { area = "Procurement" });
            }

            var caseModel = await BuildCaseModelAsync(inquiry.ProcurementCaseId, cancellationToken);
            if (caseModel == null) return NotFound();
            var names = await ResolveUserDisplayNamesAsync(
                new[] { inquiry.CreatedById, inquiry.UpdatedById, inquiry.ContactUserId }, cancellationToken);

            var model = new ProcurementInquiryDetailsViewModel
            {
                Id = inquiry.Id,
                InquiryNo = inquiry.InquiryNo,
                RoundNo = inquiry.RoundNo,
                Status = inquiry.Status,
                StatusDisplayName = ProcurementInquiryStatusCodes.GetDisplayName(inquiry.Status),
                InquiryDate = inquiry.InquiryDate,
                QuoteDueDate = inquiry.QuoteDueDate,
                CurrencyCode = inquiry.CurrencyCode,
                TaxModeCode = inquiry.TaxModeCode,
                TaxModeDisplayName = ProcurementInquiryTaxModes.GetDisplayName(inquiry.TaxModeCode),
                Subject = inquiry.Subject,
                Description = inquiry.Description,
                Remark = inquiry.Remark,
                CreatedByName = GetName(names, inquiry.CreatedById),
                CreatedAt = inquiry.CreatedAt,
                UpdatedByName = GetName(names, inquiry.UpdatedById),
                UpdatedAt = inquiry.UpdatedAt,
                Case = caseModel,
                CanEdit = caseModel.CanProcess && inquiry.Status == ProcurementInquiryStatusCodes.Draft,
                CanIssue = caseModel.CanProcess && inquiry.Status == ProcurementInquiryStatusCodes.Draft
            };

            model.Vendors = await (
                from inquiryVendor in _db.ProcurementInquiryVendors.AsNoTracking()
                join vendorMaster in _db.Vendors.AsNoTracking()
                    on inquiryVendor.VendorId equals vendorMaster.Id into vendorMasters
                from vendorMaster in vendorMasters.DefaultIfEmpty()
                where inquiryVendor.ProcurementInquiryId == id && inquiryVendor.IsActive
                orderby inquiryVendor.SortOrder, inquiryVendor.Id
                select new ProcurementInquiryVendorViewModel
                {
                    Id = inquiryVendor.Id,
                    VendorId = inquiryVendor.VendorId,
                    VendorCode = inquiryVendor.VendorCodeSnapshot,
                    VendorName = inquiryVendor.VendorNameSnapshot,
                    ShortName = vendorMaster != null ? vendorMaster.ShortName : null,
                    ContactPerson = inquiryVendor.ContactPersonSnapshot,
                    ContactPhone = inquiryVendor.ContactPhoneSnapshot,
                    ContactEmail = inquiryVendor.ContactEmailSnapshot
                }).ToListAsync(cancellationToken);

            var inquiryVendorIds = model.Vendors.Select(x => x.Id).ToList();
            var quotations = await _db.ProcurementVendorQuotations.AsNoTracking()
                .Where(x => inquiryVendorIds.Contains(x.ProcurementInquiryVendorId) && x.IsActive)
                .ToListAsync(cancellationToken);
            var quotationMap = quotations.ToDictionary(x => x.ProcurementInquiryVendorId);
            foreach (var vendor in model.Vendors)
            {
                if (quotationMap.TryGetValue(vendor.Id, out var quotation))
                {
                    vendor.QuotationId = quotation.Id;
                    vendor.QuotationNo = quotation.QuotationNo;
                    vendor.QuotationStatus = quotation.Status;
                    vendor.QuotationStatusDisplayName = ProcurementVendorQuotationStatusCodes.GetDisplayName(quotation.Status);
                    vendor.QuotationTotalAmount = quotation.TotalAmount;
                    vendor.QuotationSubmittedAt = quotation.SubmittedAt;
                }
                vendor.CanCreateQuotation = caseModel.CanProcess
                    && inquiry.Status == ProcurementInquiryStatusCodes.Issued
                    && !vendor.QuotationId.HasValue;
            }

            model.InquiryItems = await _db.ProcurementInquiryItems.AsNoTracking()
                .Where(x => x.ProcurementInquiryId == id && x.IsActive)
                .OrderBy(x => x.LineNo).ThenBy(x => x.Id)
                .Select(x => new ProcurementInquiryItemViewModel
                {
                    Id = x.Id,
                    LineNo = x.LineNo,
                    Description = x.DescriptionSnapshot,
                    Spec = x.SpecSnapshot,
                    Quantity = x.Quantity,
                    Unit = x.UnitSnapshot,
                    RequiredDate = x.RequiredDate,
                    DeliveryLocation = x.DeliveryLocationSnapshot,
                    Remark = x.Remark
                }).ToListAsync(cancellationToken);
            model.VendorCount = model.Vendors.Count;
            model.ItemCount = model.InquiryItems.Count;
            return View(model);
        }

        [HttpGet("{id:int}/Edit")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var inquiry = await _db.ProcurementInquiries.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (inquiry == null) return NotFound();

            var caseModel = await BuildCaseModelAsync(inquiry.ProcurementCaseId, cancellationToken);
            if (caseModel == null) return NotFound();
            if (!caseModel.CanProcess) return Forbid();
            if (inquiry.Status != ProcurementInquiryStatusCodes.Draft)
            {
                TempData["ErrorMessage"] = "只有草稿詢價單可以編輯。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var model = new ProcurementInquiryEditViewModel
            {
                Id = inquiry.Id,
                ProcurementCaseId = inquiry.ProcurementCaseId,
                InquiryNo = inquiry.InquiryNo,
                RoundNo = inquiry.RoundNo,
                InquiryDate = inquiry.InquiryDate,
                QuoteDueDate = inquiry.QuoteDueDate,
                CurrencyCode = inquiry.CurrencyCode,
                TaxModeCode = inquiry.TaxModeCode,
                Subject = inquiry.Subject,
                Description = inquiry.Description,
                Remark = inquiry.Remark,
                Case = caseModel,
                SelectedVendorIds = await _db.ProcurementInquiryVendors.AsNoTracking()
                    .Where(x => x.ProcurementInquiryId == id && x.IsActive).Select(x => x.VendorId).ToListAsync(cancellationToken),
                SelectedItemIds = await _db.ProcurementInquiryItems.AsNoTracking()
                    .Where(x => x.ProcurementInquiryId == id && x.IsActive).Select(x => x.PurchaseRequestItemId).ToListAsync(cancellationToken)
            };
            await FillEditOptionsAsync(model, false, cancellationToken);
            return View(model);
        }

        [HttpPost("{id:int}/Edit")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProcurementInquiryEditViewModel model, CancellationToken cancellationToken)
        {
            var inquiry = await _db.ProcurementInquiries
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (inquiry == null) return NotFound();
            var caseModel = await BuildCaseModelAsync(inquiry.ProcurementCaseId, cancellationToken);
            if (caseModel == null) return NotFound();
            if (!caseModel.CanProcess) return Forbid();
            if (inquiry.Status != ProcurementInquiryStatusCodes.Draft)
            {
                TempData["ErrorMessage"] = "只有草稿詢價單可以編輯。";
                return RedirectToAction(nameof(Details), new { id });
            }

            model.Id = id;
            model.ProcurementCaseId = inquiry.ProcurementCaseId;
            model.InquiryNo = inquiry.InquiryNo;
            model.RoundNo = inquiry.RoundNo;
            model.Case = caseModel;
            NormalizeAndValidate(model);
            var resolvedItemIds = await GetResolvedPurchaseRequestItemIdsAsync(inquiry.ProcurementCaseId, cancellationToken);
            if (model.SelectedItemIds.Any(id => resolvedItemIds.Contains(id)))
                ModelState.AddModelError(nameof(model.SelectedItemIds), "已完成採購決策的品項不可再次加入詢價。");
            var source = await LoadSourceAsync(inquiry.ProcurementCaseId, model.SelectedVendorIds, model.SelectedItemIds, cancellationToken);
            ValidateSource(model, source);
            if (!ModelState.IsValid)
            {
                await FillEditOptionsAsync(model, false, cancellationToken);
                return View(model);
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(currentUserId)) return Challenge();
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            var now = DateTime.UtcNow;
            inquiry.InquiryDate = model.InquiryDate.Date;
            inquiry.QuoteDueDate = model.QuoteDueDate?.Date;
            inquiry.CurrencyCode = model.CurrencyCode;
            inquiry.TaxModeCode = model.TaxModeCode;
            inquiry.Subject = NullIfWhiteSpace(model.Subject);
            inquiry.Description = NullIfWhiteSpace(model.Description);
            inquiry.Remark = NullIfWhiteSpace(model.Remark);
            inquiry.UpdatedById = currentUserId;
            inquiry.UpdatedAt = now;

            var oldVendors = await _db.ProcurementInquiryVendors.Where(x => x.ProcurementInquiryId == id).ToListAsync(cancellationToken);
            var oldItems = await _db.ProcurementInquiryItems.Where(x => x.ProcurementInquiryId == id).ToListAsync(cancellationToken);
            _db.ProcurementInquiryVendors.RemoveRange(oldVendors);
            _db.ProcurementInquiryItems.RemoveRange(oldItems);
            await _db.SaveChangesAsync(cancellationToken);
            AddInquiryChildren(id, source, now);

            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROCUREMENT_CASE",
                DocId = inquiry.ProcurementCaseId,
                OldStatus = caseModel.CaseStatus,
                NewStatus = caseModel.CaseStatus,
                Action = "UpdateInquiry",
                StepName = "修改詢價",
                ChangedById = currentUserId,
                ChangedAt = now,
                Remark = $"修改詢價單 {inquiry.InquiryNo}；詢價廠商 {source.Vendors.Count} 家，品項 {source.Items.Count} 項。"
            });

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TempData["SuccessMessage"] = $"詢價單 {inquiry.InquiryNo} 已更新。";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost("{id:int}/Issue")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Issue(int id, CancellationToken cancellationToken)
        {
            var inquiry = await _db.ProcurementInquiries
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (inquiry == null) return NotFound();
            var caseModel = await BuildCaseModelAsync(inquiry.ProcurementCaseId, cancellationToken);
            if (caseModel == null) return NotFound();
            if (!caseModel.CanProcess) return Forbid();
            if (inquiry.Status != ProcurementInquiryStatusCodes.Draft)
            {
                TempData["ErrorMessage"] = "只有草稿詢價單可以發出。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var vendorCount = await _db.ProcurementInquiryVendors.CountAsync(
                x => x.ProcurementInquiryId == id && x.IsActive, cancellationToken);
            var itemCount = await _db.ProcurementInquiryItems.CountAsync(
                x => x.ProcurementInquiryId == id && x.IsActive, cancellationToken);
            if (vendorCount == 0 || itemCount == 0)
            {
                TempData["ErrorMessage"] = "詢價單必須包含至少一家廠商與一項品項才能發出。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(currentUserId)) return Challenge();
            var now = DateTime.UtcNow;

            await using var transaction = await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);

            var hasLaterRound = await _db.ProcurementInquiries.AnyAsync(
                x => x.ProcurementCaseId == inquiry.ProcurementCaseId
                     && x.IsActive
                     && x.RoundNo > inquiry.RoundNo,
                cancellationToken);
            if (hasLaterRound)
            {
                await transaction.RollbackAsync(cancellationToken);
                TempData["ErrorMessage"] = "已有後續輪次，無法再發出這一輪詢價。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var previousIssuedInquiries = await _db.ProcurementInquiries
                .Where(x => x.ProcurementCaseId == inquiry.ProcurementCaseId
                            && x.Id != inquiry.Id
                            && x.IsActive
                            && x.RoundNo < inquiry.RoundNo
                            && (x.Status == ProcurementInquiryStatusCodes.Issued
                                || x.Status == ProcurementInquiryStatusCodes.QuotationCompleted
                                || x.Status == ProcurementInquiryStatusCodes.ComparisonCompleted))
                .OrderBy(x => x.RoundNo)
                .ToListAsync(cancellationToken);

            foreach (var previousInquiry in previousIssuedInquiries)
            {
                previousInquiry.Status = ProcurementInquiryStatusCodes.Closed;
                previousInquiry.UpdatedById = currentUserId;
                previousInquiry.UpdatedAt = now;
                _db.StatusLogs.Add(new StatusLog
                {
                    DocType = "PROCUREMENT_CASE",
                    DocId = inquiry.ProcurementCaseId,
                    OldStatus = caseModel.CaseStatus,
                    NewStatus = caseModel.CaseStatus,
                    Action = "AutoClosePreviousInquiry",
                    StepName = "結束前輪詢價",
                    ChangedById = currentUserId,
                    ChangedAt = now,
                    Remark = $"因第 {inquiry.RoundNo} 輪詢價 {inquiry.InquiryNo} 發出，自動結束第 {previousInquiry.RoundNo} 輪詢價 {previousInquiry.InquiryNo}。"
                });
            }

            if (previousIssuedInquiries.Count > 0)
                await _db.SaveChangesAsync(cancellationToken);

            inquiry.Status = ProcurementInquiryStatusCodes.Issued;
            inquiry.UpdatedById = currentUserId;
            inquiry.UpdatedAt = now;
            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROCUREMENT_CASE",
                DocId = inquiry.ProcurementCaseId,
                OldStatus = caseModel.CaseStatus,
                NewStatus = caseModel.CaseStatus,
                Action = "IssueInquiry",
                StepName = "發出詢價",
                ChangedById = currentUserId,
                ChangedAt = now,
                Remark = $"發出第 {inquiry.RoundNo} 輪詢價：{inquiry.InquiryNo}；詢價廠商 {vendorCount} 家，品項 {itemCount} 項。"
            });
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TempData["SuccessMessage"] = previousIssuedInquiries.Count > 0
                ? $"詢價單 {inquiry.InquiryNo} 已發出，前一輪詢價已自動結束。"
                : $"詢價單 {inquiry.InquiryNo} 已確認發出，後續可登錄廠商報價。";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost("{id:int}/DeleteDraft")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteDraft(int id, CancellationToken cancellationToken)
        {
            var inquiry = await _db.ProcurementInquiries
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (inquiry == null) return NotFound();

            var caseModel = await BuildCaseModelAsync(inquiry.ProcurementCaseId, cancellationToken);
            if (caseModel == null) return NotFound();
            if (!caseModel.CanProcess) return Forbid();

            if (inquiry.Status != ProcurementInquiryStatusCodes.Draft)
            {
                TempData["ErrorMessage"] = "只有尚未發出的詢價草稿可以刪除。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var hasLaterRound = await _db.ProcurementInquiries.AsNoTracking().AnyAsync(
                x => x.ProcurementCaseId == inquiry.ProcurementCaseId
                     && x.IsActive
                     && x.RoundNo > inquiry.RoundNo,
                cancellationToken);
            if (hasLaterRound)
            {
                TempData["ErrorMessage"] = "已有後續輪次，請先刪除最新一輪詢價草稿。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var inquiryVendorIds = await _db.ProcurementInquiryVendors.AsNoTracking()
                .Where(x => x.ProcurementInquiryId == id && x.IsActive)
                .Select(x => x.Id)
                .ToListAsync(cancellationToken);

            var hasQuotation = await _db.ProcurementVendorQuotations.AsNoTracking()
                .AnyAsync(x => inquiryVendorIds.Contains(x.ProcurementInquiryVendorId) && x.IsActive, cancellationToken);
            var hasRecommendation = await _db.ProcurementRecommendations.AsNoTracking()
                .AnyAsync(x => x.ProcurementInquiryId == id && x.IsActive, cancellationToken);
            if (hasQuotation || hasRecommendation)
            {
                TempData["ErrorMessage"] = "此詢價草稿已有後續報價或採購建議資料，無法刪除。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var procurementCaseId = inquiry.ProcurementCaseId;
            var inquiryNo = inquiry.InquiryNo;
            _db.ProcurementInquiries.Remove(inquiry);
            await _db.SaveChangesAsync(cancellationToken);

            TempData["SuccessMessage"] = $"詢價草稿 {inquiryNo} 已刪除。";
            return RedirectToAction(nameof(Index), new { procurementCaseId });
        }

        [HttpGet("VendorLookup")]
        public async Task<IActionResult> VendorLookup(string? keyword, CancellationToken cancellationToken)
        {
            var term = (keyword ?? string.Empty).Trim();
            var query = _db.Vendors.AsNoTracking().Where(x => x.IsActive);
            if (!string.IsNullOrWhiteSpace(term))
            {
                query = query.Where(x =>
                    (x.VendorCode != null && x.VendorCode.Contains(term)) ||
                    x.VendorName.Contains(term) ||
                    x.ShortName.Contains(term) ||
                    (x.TaxIdNumber != null && x.TaxIdNumber.Contains(term)));
            }

            var rows = await query.OrderBy(x => x.SortOrder).ThenBy(x => x.VendorName).Take(30)
                .Select(x => new
                {
                    vendorId = x.Id,
                    vendorCode = x.VendorCode,
                    vendorName = x.VendorName,
                    shortName = x.ShortName,
                    contactId = x.Contacts.Where(c => c.IsActive).OrderByDescending(c => c.IsPrimary).ThenBy(c => c.SortOrder).Select(c => (int?)c.Id).FirstOrDefault(),
                    contactPerson = x.Contacts.Where(c => c.IsActive).OrderByDescending(c => c.IsPrimary).ThenBy(c => c.SortOrder).Select(c => c.ContactName).FirstOrDefault(),
                    contactPhone = x.Contacts.Where(c => c.IsActive).OrderByDescending(c => c.IsPrimary).ThenBy(c => c.SortOrder).Select(c => c.Phone ?? c.Mobile).FirstOrDefault(),
                    contactEmail = x.Contacts.Where(c => c.IsActive).OrderByDescending(c => c.IsPrimary).ThenBy(c => c.SortOrder).Select(c => c.Email).FirstOrDefault()
                }).ToListAsync(cancellationToken);
            return Json(rows);
        }

        private void NormalizeAndValidate(ProcurementInquiryEditViewModel model)
        {
            model.CurrencyCode = (model.CurrencyCode ?? string.Empty).Trim().ToUpperInvariant();
            model.TaxModeCode = (model.TaxModeCode ?? string.Empty).Trim().ToUpperInvariant();
            model.SelectedVendorIds = (model.SelectedVendorIds ?? new()).Where(x => x > 0).Distinct().ToList();
            model.SelectedItemIds = (model.SelectedItemIds ?? new()).Where(x => x > 0).Distinct().ToList();
            if (model.QuoteDueDate.HasValue && model.QuoteDueDate.Value.Date < model.InquiryDate.Date)
                ModelState.AddModelError(nameof(model.QuoteDueDate), "報價截止日不得早於詢價日期。");
            if (model.TaxModeCode is not (ProcurementInquiryTaxModes.Exclusive or ProcurementInquiryTaxModes.Inclusive))
                ModelState.AddModelError(nameof(model.TaxModeCode), "稅別不正確。");
        }

        private void ValidateSource(ProcurementInquiryEditViewModel model, InquirySource source)
        {
            if (model.SelectedVendorIds.Count == 0)
                ModelState.AddModelError(nameof(model.SelectedVendorIds), "請至少選擇一家詢價廠商。");
            else if (source.Vendors.Count != model.SelectedVendorIds.Count)
                ModelState.AddModelError(nameof(model.SelectedVendorIds), "部分詢價廠商不存在或已停用，請重新選擇。");
            if (model.SelectedItemIds.Count == 0)
                ModelState.AddModelError(nameof(model.SelectedItemIds), "請至少選擇一項詢價品項。");
            else if (source.Items.Count != model.SelectedItemIds.Count)
                ModelState.AddModelError(nameof(model.SelectedItemIds), "部分詢價品項不存在或已停用，請重新選擇。");
        }

        private async Task<InquirySource> LoadSourceAsync(
            int procurementCaseId, List<int> vendorIds, List<int> itemIds, CancellationToken cancellationToken)
        {
            var purchaseRequestId = await _db.ProcurementCases.AsNoTracking()
                .Where(x => x.Id == procurementCaseId && x.IsActive)
                .Select(x => (int?)x.PurchaseRequestId)
                .FirstOrDefaultAsync(cancellationToken);
            if (!purchaseRequestId.HasValue) return new InquirySource();

            var vendors = await _db.Vendors.AsNoTracking()
                .Where(x => vendorIds.Contains(x.Id) && x.IsActive)
                .Select(x => new SourceVendor
                {
                    Id = x.Id,
                    Code = x.VendorCode,
                    Name = x.VendorName,
                    ContactId = x.Contacts.Where(c => c.IsActive).OrderByDescending(c => c.IsPrimary).ThenBy(c => c.SortOrder).Select(c => (int?)c.Id).FirstOrDefault(),
                    ContactPerson = x.Contacts.Where(c => c.IsActive).OrderByDescending(c => c.IsPrimary).ThenBy(c => c.SortOrder).Select(c => c.ContactName).FirstOrDefault(),
                    ContactPhone = x.Contacts.Where(c => c.IsActive).OrderByDescending(c => c.IsPrimary).ThenBy(c => c.SortOrder).Select(c => c.Phone ?? c.Mobile).FirstOrDefault(),
                    ContactEmail = x.Contacts.Where(c => c.IsActive).OrderByDescending(c => c.IsPrimary).ThenBy(c => c.SortOrder).Select(c => c.Email).FirstOrDefault()
                }).ToListAsync(cancellationToken);

            var itemRows = await _db.PurchaseRequestItems.AsNoTracking()
                .Where(x => x.PurchaseRequestId == purchaseRequestId.Value && itemIds.Contains(x.Id) && x.IsActive)
                .OrderBy(x => x.LineNo).ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);
            var allocatedQuantities = await GetAllocatedQuantitiesAsync(procurementCaseId, cancellationToken);
            var items = itemRows
                .Select(x => new SourceItem
                {
                    Id = x.Id,
                    LineNo = x.LineNo,
                    Description = x.Description,
                    Spec = x.Spec,
                    Quantity = Math.Max(0m, x.Quantity - allocatedQuantities.GetValueOrDefault(x.Id)),
                    Unit = x.Unit,
                    RequiredDate = x.RequiredDate,
                    DeliveryLocation = x.DeliveryLocation,
                    Remark = x.Remark
                })
                .Where(x => x.Quantity > 0m)
                .ToList();
            return new InquirySource { Vendors = vendors, Items = items };
        }

        private void AddInquiryChildren(int inquiryId, InquirySource source, DateTime now)
        {
            _db.ProcurementInquiryVendors.AddRange(source.Vendors.Select((x, index) => new ProcurementInquiryVendor
            {
                ProcurementInquiryId = inquiryId,
                VendorId = x.Id,
                VendorCodeSnapshot = x.Code,
                VendorNameSnapshot = x.Name,
                VendorContactId = x.ContactId,
                ContactPersonSnapshot = x.ContactPerson,
                ContactPhoneSnapshot = x.ContactPhone,
                ContactEmailSnapshot = x.ContactEmail,
                SortOrder = (index + 1) * 10,
                IsActive = true,
                CreatedAt = now
            }));
            _db.ProcurementInquiryItems.AddRange(source.Items.Select(x => new ProcurementInquiryItem
            {
                ProcurementInquiryId = inquiryId,
                PurchaseRequestItemId = x.Id,
                LineNo = x.LineNo,
                DescriptionSnapshot = x.Description,
                SpecSnapshot = x.Spec,
                Quantity = x.Quantity,
                UnitSnapshot = x.Unit,
                RequiredDate = x.RequiredDate,
                DeliveryLocationSnapshot = x.DeliveryLocation,
                Remark = x.Remark,
                IsActive = true,
                CreatedAt = now
            }));
        }

        private async Task FillEditOptionsAsync(ProcurementInquiryEditViewModel model, bool selectAllItems, CancellationToken cancellationToken)
        {
            model.Case = await BuildCaseModelAsync(model.ProcurementCaseId, cancellationToken) ?? model.Case;
            var suggestedVendorIds = await _db.PurchaseRequestSuggestedVendors.AsNoTracking()
                .Where(x => x.PurchaseRequestId == model.Case.PurchaseRequestId && x.IsActive && x.VendorId.HasValue)
                .Select(x => x.VendorId!.Value).Distinct().ToListAsync(cancellationToken);
            var optionVendorIds = suggestedVendorIds.Concat(model.SelectedVendorIds).Distinct().ToList();
            var suggestionRemarks = await _db.PurchaseRequestSuggestedVendors.AsNoTracking()
                .Where(x => x.PurchaseRequestId == model.Case.PurchaseRequestId && x.IsActive && x.VendorId.HasValue)
                .GroupBy(x => x.VendorId!.Value)
                .Select(x => new { VendorId = x.Key, Remark = x.Select(y => y.Remark).FirstOrDefault() })
                .ToDictionaryAsync(x => x.VendorId, x => x.Remark, cancellationToken);

            model.VendorOptions = await _db.Vendors.AsNoTracking()
                .Where(x => optionVendorIds.Contains(x.Id) && x.IsActive)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.VendorName)
                .Select(x => new ProcurementInquiryVendorOptionViewModel
                {
                    VendorId = x.Id,
                    VendorCode = x.VendorCode,
                    VendorName = x.VendorName,
                    ShortName = x.ShortName,
                    ContactId = x.Contacts.Where(c => c.IsActive).OrderByDescending(c => c.IsPrimary).ThenBy(c => c.SortOrder).Select(c => (int?)c.Id).FirstOrDefault(),
                    ContactPerson = x.Contacts.Where(c => c.IsActive).OrderByDescending(c => c.IsPrimary).ThenBy(c => c.SortOrder).Select(c => c.ContactName).FirstOrDefault(),
                    ContactPhone = x.Contacts.Where(c => c.IsActive).OrderByDescending(c => c.IsPrimary).ThenBy(c => c.SortOrder).Select(c => c.Phone ?? c.Mobile).FirstOrDefault(),
                    ContactEmail = x.Contacts.Where(c => c.IsActive).OrderByDescending(c => c.IsPrimary).ThenBy(c => c.SortOrder).Select(c => c.Email).FirstOrDefault(),
                    IsSuggested = suggestedVendorIds.Contains(x.Id)
                }).ToListAsync(cancellationToken);
            foreach (var option in model.VendorOptions)
                option.SuggestedRemark = suggestionRemarks.GetValueOrDefault(option.VendorId);

            var allocatedQuantities = await GetAllocatedQuantitiesAsync(model.ProcurementCaseId, cancellationToken);
            var purchaseRequestItems = await _db.PurchaseRequestItems.AsNoTracking()
                .Where(x => x.PurchaseRequestId == model.Case.PurchaseRequestId && x.IsActive)
                .OrderBy(x => x.LineNo).ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);

            model.ItemOptions = purchaseRequestItems.Select(x =>
            {
                var remainingQuantity = Math.Max(0m, x.Quantity - allocatedQuantities.GetValueOrDefault(x.Id));
                return new ProcurementInquiryItemOptionViewModel
                {
                    PurchaseRequestItemId = x.Id,
                    LineNo = x.LineNo,
                    Description = x.Description,
                    Spec = x.Spec,
                    Quantity = remainingQuantity,
                    Unit = x.Unit,
                    RequiredDate = x.RequiredDate,
                    DeliveryLocation = x.DeliveryLocation,
                    Remark = x.Remark,
                    IsProcurementDecided = remainingQuantity <= 0m
                };
            }).ToList();
            if (selectAllItems && model.SelectedItemIds.Count == 0)
                model.SelectedItemIds = model.ItemOptions.Where(x => !x.IsProcurementDecided).Select(x => x.PurchaseRequestItemId).ToList();
        }

        private async Task<HashSet<int>> GetResolvedPurchaseRequestItemIdsAsync(int procurementCaseId, CancellationToken cancellationToken)
        {
            var purchaseRequestId = await _db.ProcurementCases.AsNoTracking()
                .Where(x => x.Id == procurementCaseId && x.IsActive)
                .Select(x => (int?)x.PurchaseRequestId)
                .FirstOrDefaultAsync(cancellationToken);
            if (!purchaseRequestId.HasValue) return new HashSet<int>();

            var items = await _db.PurchaseRequestItems.AsNoTracking()
                .Where(x => x.PurchaseRequestId == purchaseRequestId.Value && x.IsActive)
                .Select(x => new { x.Id, x.Quantity })
                .ToListAsync(cancellationToken);
            var allocated = await GetAllocatedQuantitiesAsync(procurementCaseId, cancellationToken);
            return items.Where(x => allocated.GetValueOrDefault(x.Id) >= x.Quantity)
                .Select(x => x.Id)
                .ToHashSet();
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
                      && (inquiry.Status == ProcurementInquiryStatusCodes.ComparisonCompleted
                          || inquiry.Status == ProcurementInquiryStatusCodes.Closed)
                select new { inquiryItem.PurchaseRequestItemId, recommendationItem.Quantity })
                .ToListAsync(cancellationToken);

            return rows.GroupBy(x => x.PurchaseRequestItemId)
                .ToDictionary(x => x.Key, x => x.Sum(y => y.Quantity));
        }

        private async Task<(bool Allowed, string Message)> CanCreateNextRoundAsync(int procurementCaseId, CancellationToken cancellationToken)
        {
            var latest = await _db.ProcurementInquiries.AsNoTracking()
                .Where(x => x.ProcurementCaseId == procurementCaseId && x.IsActive)
                .OrderByDescending(x => x.RoundNo)
                .ThenByDescending(x => x.Id)
                .Select(x => new { x.RoundNo, x.Status })
                .FirstOrDefaultAsync(cancellationToken);

            if (latest == null) return (true, string.Empty);
            if (latest.Status == ProcurementInquiryStatusCodes.ComparisonCompleted) return (true, string.Empty);

            return (false, $"第 {latest.RoundNo} 輪尚未完成比價，請先完成本輪比價後，再建立下一輪詢價。");
        }

        private async Task<ProcurementInquiryCaseViewModel?> BuildCaseModelAsync(int procurementCaseId, CancellationToken cancellationToken)
        {
            var row = await (
                from pc in _db.ProcurementCases.AsNoTracking()
                join pr in _db.PurchaseRequests.AsNoTracking() on pc.PurchaseRequestId equals pr.Id
                join projectJoin in _db.Projects.AsNoTracking() on pr.ProjectId equals projectJoin.Id into projects
                from project in projects.DefaultIfEmpty()
                where pc.Id == procurementCaseId && pc.IsActive && pr.IsActive
                select new
                {
                    pc.Id,
                    pc.ProcurementNo,
                    pc.BuyerUserId,
                    pc.Status,
                    PurchaseRequestId = pr.Id,
                    PurchaseRequestNo = pr.RequestNo,
                    ProjectNo = project != null ? project.ProjectNo : null,
                    ProjectName = project != null ? project.ProjectNameCN : null
                }).FirstOrDefaultAsync(cancellationToken);
            if (row == null) return null;

            var names = await ResolveUserDisplayNamesAsync(new[] { row.BuyerUserId }, cancellationToken);
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var hasPermission = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ProcessProcurementCases)).Succeeded;
            var statusAllowsInquiry = row.Status is ProcurementCaseStatusCodes.Open
                or ProcurementCaseStatusCodes.Quotation
                or ProcurementCaseStatusCodes.Comparison;
            var canProcess = hasPermission && statusAllowsInquiry &&
                (User.IsInRole("SYSTEM_ADMINISTRATOR") ||
                 (!string.IsNullOrWhiteSpace(currentUserId) && string.Equals(currentUserId, row.BuyerUserId, StringComparison.OrdinalIgnoreCase)));
            return new ProcurementInquiryCaseViewModel
            {
                ProcurementCaseId = row.Id,
                ProcurementNo = row.ProcurementNo,
                PurchaseRequestId = row.PurchaseRequestId,
                PurchaseRequestNo = row.PurchaseRequestNo,
                ProjectNo = row.ProjectNo,
                ProjectName = row.ProjectName,
                BuyerName = GetName(names, row.BuyerUserId),
                CaseStatus = row.Status,
                CaseStatusDisplayName = ProcurementCaseStatusCodes.GetDisplayName(row.Status),
                CanProcess = canProcess
            };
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

        private static string BuildInquiryNo(string procurementNo, int roundNo)
        {
            var baseNo = procurementNo.StartsWith("PROC-", StringComparison.OrdinalIgnoreCase)
                ? procurementNo[5..]
                : procurementNo;
            return $"RFQ-{baseNo}-{roundNo:00}";
        }

        private static string? NullIfWhiteSpace(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static string? GetName(IReadOnlyDictionary<string, string> names, string? userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return null;
            return names.TryGetValue(userId, out var value) ? value : userId;
        }

        private sealed class InquirySource
        {
            public List<SourceVendor> Vendors { get; set; } = new();
            public List<SourceItem> Items { get; set; } = new();
        }

        private sealed class SourceVendor
        {
            public int Id { get; set; }
            public string? Code { get; set; }
            public string Name { get; set; } = string.Empty;
            public int? ContactId { get; set; }
            public string? ContactPerson { get; set; }
            public string? ContactPhone { get; set; }
            public string? ContactEmail { get; set; }
        }

        private sealed class SourceItem
        {
            public int Id { get; set; }
            public int LineNo { get; set; }
            public string Description { get; set; } = string.Empty;
            public string? Spec { get; set; }
            public decimal Quantity { get; set; }
            public string? Unit { get; set; }
            public DateTime? RequiredDate { get; set; }
            public string? DeliveryLocation { get; set; }
            public string? Remark { get; set; }
        }
    }
}
