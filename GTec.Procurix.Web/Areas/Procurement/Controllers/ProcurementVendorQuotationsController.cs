using System.Security.Claims;
using GTec.Application.Procurement.PR;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Authorization;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Procurement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Procurement.Controllers
{
    [Area("Procurement")]
    [Route("Procurement/VendorQuotations")]
    [Authorize(Policy = ProjectPermissionCodes.ViewProcurementCases)]
    public class ProcurementVendorQuotationsController : Controller
    {
        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".xlsx", ".xls", ".docx", ".doc", ".jpg", ".jpeg", ".png"
        };
        private const long MaxAttachmentSizeBytes = 20_000_000;
        private const int MaxAttachmentCount = 10;

        private readonly ApplicationDbContext _db;
        private readonly IAuthorizationService _authorizationService;
        private readonly IFileStorageAppService _fileStorage;
        private readonly IWebHostEnvironment _environment;

        public ProcurementVendorQuotationsController(
            ApplicationDbContext db,
            IAuthorizationService authorizationService,
            IFileStorageAppService fileStorage,
            IWebHostEnvironment environment)
        {
            _db = db;
            _authorizationService = authorizationService;
            _fileStorage = fileStorage;
            _environment = environment;
        }

        [HttpGet("Create/{inquiryVendorId:int}")]
        public async Task<IActionResult> Create(int inquiryVendorId, CancellationToken cancellationToken)
        {
            var context = await BuildContextAsync(inquiryVendorId, cancellationToken);
            if (context == null) return NotFound();
            if (!context.CanProcess) return Forbid();

            var existingId = await _db.ProcurementVendorQuotations.AsNoTracking()
                .Where(x => x.ProcurementInquiryVendorId == inquiryVendorId && x.IsActive)
                .Select(x => (int?)x.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (existingId.HasValue) return RedirectToAction(nameof(Details), new { id = existingId.Value });

            var model = new ProcurementVendorQuotationEditViewModel
            {
                ProcurementInquiryVendorId = inquiryVendorId,
                QuotationDate = DateTime.Today,
                ValidUntilDate = DateTime.Today.AddDays(30),
                CurrencyCode = await _db.ProcurementInquiries.AsNoTracking()
                    .Where(x => x.Id == context.InquiryId)
                    .Select(x => x.CurrencyCode)
                    .FirstAsync(cancellationToken),
                Context = context,
                Items = await BuildItemOptionsAsync(context.InquiryId, null, cancellationToken)
            };
            await LoadTermOptionsAsync(model, cancellationToken);
            return View(model);
        }

        [HttpPost("Create/{inquiryVendorId:int}")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(200_000_000)]
        public async Task<IActionResult> Create(
            int inquiryVendorId,
            ProcurementVendorQuotationEditViewModel model,
            List<IFormFile>? uploadFiles,
            CancellationToken cancellationToken)
        {
            model.ProcurementInquiryVendorId = inquiryVendorId;
            var context = await BuildContextAsync(inquiryVendorId, cancellationToken);
            if (context == null) return NotFound();
            if (!context.CanProcess) return Forbid();
            model.Context = context;
            NormalizeAndValidate(model);
            await ResolveTermCodesAsync(model, cancellationToken);
            await ValidateItemsAsync(context.InquiryId, model, cancellationToken);
            ValidateAttachmentFiles(uploadFiles);
            if (!_environment.IsDevelopment() && ActiveFiles(uploadFiles).Count == 0)
                ModelState.AddModelError("uploadFiles", "請至少上傳一個廠商報價單檔案。");
            if (await _db.ProcurementVendorQuotations.AnyAsync(
                    x => x.ProcurementInquiryVendorId == inquiryVendorId && x.IsActive, cancellationToken))
                ModelState.AddModelError(string.Empty, "這家廠商已建立報價，請直接進入既有報價。");

            if (!ModelState.IsValid)
            {
                model.Items = await MergeItemOptionsAsync(context.InquiryId, model.Items, cancellationToken);
                await LoadTermOptionsAsync(model, cancellationToken);
                TempData["ErrorMessage"] = "草稿未儲存，請修正紅框欄位後再試一次。";
                return View(model);
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(currentUserId)) return Challenge();
            var now = DateTime.UtcNow;
            var quotation = new ProcurementVendorQuotation
            {
                ProcurementInquiryVendorId = inquiryVendorId,
                QuotationNo = await BuildQuotationNoAsync(context, cancellationToken),
                Status = ProcurementVendorQuotationStatusCodes.Draft,
                CreatedById = currentUserId,
                CreatedAt = now,
                IsActive = true
            };
            ApplyHeader(quotation, model, currentUserId, now);

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            _db.ProcurementVendorQuotations.Add(quotation);
            await _db.SaveChangesAsync(cancellationToken);
            AddItems(quotation.Id, model.Items, now);
            await UploadAttachmentsAsync(quotation.Id, uploadFiles, currentUserId, cancellationToken);
            AddStatusLog(context, "CreateVendorQuotation", "建立廠商報價",
                $"建立 {context.VendorName} 報價草稿 {quotation.QuotationNo}，上傳 {ActiveFiles(uploadFiles).Count} 個報價檔案。", currentUserId, now);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            TempData["SuccessMessage"] = $"廠商報價 {quotation.QuotationNo} 已建立。";
            return RedirectToAction(nameof(Details), new { id = quotation.Id });
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var quotation = await _db.ProcurementVendorQuotations.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (quotation == null) return NotFound();
            var context = await BuildContextAsync(quotation.ProcurementInquiryVendorId, cancellationToken);
            if (context == null) return NotFound();
            var names = await ResolveUserNamesAsync(
                new[] { quotation.CreatedById, quotation.UpdatedById, quotation.SubmittedById }, cancellationToken);

            var model = new ProcurementVendorQuotationDetailsViewModel
            {
                Id = quotation.Id,
                ProcurementInquiryVendorId = quotation.ProcurementInquiryVendorId,
                QuotationNo = quotation.QuotationNo,
                Status = quotation.Status,
                StatusDisplayName = ProcurementVendorQuotationStatusCodes.GetDisplayName(quotation.Status),
                QuotationDate = quotation.QuotationDate,
                ValidUntilDate = quotation.ValidUntilDate,
                CurrencyCode = quotation.CurrencyCode,
                TaxRate = quotation.TaxRate,
                SubtotalAmount = quotation.SubtotalAmount,
                DiscountAmount = quotation.DiscountAmount,
                FreightAmount = quotation.FreightAmount,
                TaxAmount = quotation.TaxAmount,
                TotalAmount = quotation.TotalAmount,
                ExpectedDeliveryDate = quotation.ExpectedDeliveryDate,
                LeadTimeDays = quotation.LeadTimeDays,
                PaymentTermCode = quotation.PaymentTermCode,
                PaymentTermText = quotation.PaymentTermText,
                DeliveryTermCode = quotation.DeliveryTermCode,
                DeliveryTermText = quotation.DeliveryTermText,
                WarrantyTermCode = quotation.WarrantyTermCode,
                WarrantyText = quotation.WarrantyText,
                VendorRemark = quotation.VendorRemark,
                InternalRemark = quotation.InternalRemark,
                Context = context,
                CreatedByName = GetName(names, quotation.CreatedById),
                CreatedAt = quotation.CreatedAt,
                UpdatedByName = GetName(names, quotation.UpdatedById),
                UpdatedAt = quotation.UpdatedAt,
                SubmittedByName = GetName(names, quotation.SubmittedById),
                SubmittedAt = quotation.SubmittedAt,
                CanEdit = context.CanProcess && quotation.Status == ProcurementVendorQuotationStatusCodes.Draft,
                CanSubmit = context.CanProcess && quotation.Status == ProcurementVendorQuotationStatusCodes.Draft,
                CanUpload = context.CanProcess && quotation.Status == ProcurementVendorQuotationStatusCodes.Draft
            };
            model.Items = await BuildItemOptionsAsync(context.InquiryId, id, cancellationToken);
            model.Attachments = await (
                from attachment in _db.ProcurementVendorQuotationAttachments.AsNoTracking()
                join file in _db.FileMasters.AsNoTracking() on attachment.FileMasterId equals file.Id
                where attachment.ProcurementVendorQuotationId == id && attachment.IsActive && file.IsActive
                orderby attachment.SortOrder, attachment.Id
                select new ProcurementVendorQuotationAttachmentViewModel
                {
                    Id = attachment.Id,
                    FileMasterId = file.Id,
                    FileName = file.DisplayName ?? file.OriginalFileName,
                    Description = attachment.Description,
                    FileSizeBytes = file.FileSizeBytes,
                    CreatedAt = attachment.CreatedAt
                }).ToListAsync(cancellationToken);
            return View(model);
        }

        [HttpGet("{id:int}/Edit")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var quotation = await _db.ProcurementVendorQuotations.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (quotation == null) return NotFound();
            var context = await BuildContextAsync(quotation.ProcurementInquiryVendorId, cancellationToken);
            if (context == null) return NotFound();
            if (!context.CanProcess) return Forbid();
            if (quotation.Status != ProcurementVendorQuotationStatusCodes.Draft)
            {
                TempData["ErrorMessage"] = "只有草稿報價可以編輯。";
                return RedirectToAction(nameof(Details), new { id });
            }
            var model = new ProcurementVendorQuotationEditViewModel
            {
                Id = quotation.Id,
                ProcurementInquiryVendorId = quotation.ProcurementInquiryVendorId,
                QuotationNo = quotation.QuotationNo,
                QuotationDate = quotation.QuotationDate,
                ValidUntilDate = quotation.ValidUntilDate,
                CurrencyCode = quotation.CurrencyCode,
                TaxRate = quotation.TaxRate,
                DiscountAmount = quotation.DiscountAmount,
                FreightAmount = quotation.FreightAmount,
                ExpectedDeliveryDate = quotation.ExpectedDeliveryDate,
                LeadTimeDays = quotation.LeadTimeDays,
                PaymentTermCode = quotation.PaymentTermCode,
                PaymentTermText = quotation.PaymentTermText,
                DeliveryTermCode = quotation.DeliveryTermCode,
                DeliveryTermText = quotation.DeliveryTermText,
                WarrantyTermCode = quotation.WarrantyTermCode,
                WarrantyText = quotation.WarrantyText,
                VendorRemark = quotation.VendorRemark,
                InternalRemark = quotation.InternalRemark,
                Context = context,
                Items = await BuildItemOptionsAsync(context.InquiryId, id, cancellationToken),
                ExistingAttachments = await BuildAttachmentViewModelsAsync(id, cancellationToken)
            };
            await LoadTermOptionsAsync(model, cancellationToken);
            return View(model);
        }

        [HttpPost("{id:int}/Edit")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(200_000_000)]
        public async Task<IActionResult> Edit(
            int id,
            ProcurementVendorQuotationEditViewModel model,
            List<IFormFile>? uploadFiles,
            CancellationToken cancellationToken)
        {
            var quotation = await _db.ProcurementVendorQuotations
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (quotation == null) return NotFound();
            var context = await BuildContextAsync(quotation.ProcurementInquiryVendorId, cancellationToken);
            if (context == null) return NotFound();
            if (!context.CanProcess) return Forbid();
            if (quotation.Status != ProcurementVendorQuotationStatusCodes.Draft)
            {
                TempData["ErrorMessage"] = "只有草稿報價可以編輯。";
                return RedirectToAction(nameof(Details), new { id });
            }

            model.Id = id;
            model.ProcurementInquiryVendorId = quotation.ProcurementInquiryVendorId;
            model.QuotationNo = quotation.QuotationNo;
            model.Context = context;
            NormalizeAndValidate(model);
            await ResolveTermCodesAsync(model, cancellationToken);
            await ValidateItemsAsync(context.InquiryId, model, cancellationToken);
            ValidateAttachmentFiles(uploadFiles);
            var existingAttachmentCount = await _db.ProcurementVendorQuotationAttachments.AsNoTracking()
                .CountAsync(x => x.ProcurementVendorQuotationId == id && x.IsActive, cancellationToken);
            if (!_environment.IsDevelopment() && existingAttachmentCount == 0 && ActiveFiles(uploadFiles).Count == 0)
                ModelState.AddModelError("uploadFiles", "請至少上傳一個廠商報價單檔案。");
            if (!ModelState.IsValid)
            {
                model.Items = await MergeItemOptionsAsync(context.InquiryId, model.Items, cancellationToken);
                model.ExistingAttachments = await BuildAttachmentViewModelsAsync(id, cancellationToken);
                await LoadTermOptionsAsync(model, cancellationToken);
                TempData["ErrorMessage"] = "草稿未儲存，請修正紅框欄位後再試一次。";
                return View(model);
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(currentUserId)) return Challenge();
            var now = DateTime.UtcNow;
            ApplyHeader(quotation, model, currentUserId, now);
            var oldItems = await _db.ProcurementVendorQuotationItems
                .Where(x => x.ProcurementVendorQuotationId == id)
                .ToListAsync(cancellationToken);
            _db.ProcurementVendorQuotationItems.RemoveRange(oldItems);
            AddItems(id, model.Items, now);
            await UploadAttachmentsAsync(id, uploadFiles, currentUserId, cancellationToken);
            AddStatusLog(context, "UpdateVendorQuotation", "修改廠商報價",
                $"修改 {context.VendorName} 報價 {quotation.QuotationNo}，含稅總額 {quotation.TotalAmount:N0}，新增 {ActiveFiles(uploadFiles).Count} 個報價檔案。", currentUserId, now);
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = $"廠商報價 {quotation.QuotationNo} 已更新。";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost("{id:int}/Submit")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Submit(int id, CancellationToken cancellationToken)
        {
            var quotation = await _db.ProcurementVendorQuotations
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (quotation == null) return NotFound();
            var context = await BuildContextAsync(quotation.ProcurementInquiryVendorId, cancellationToken);
            if (context == null) return NotFound();
            if (!context.CanProcess) return Forbid();
            if (quotation.Status != ProcurementVendorQuotationStatusCodes.Draft)
            {
                TempData["ErrorMessage"] = "只有草稿報價可以正式送出。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var items = await _db.ProcurementVendorQuotationItems.AsNoTracking()
                .Where(x => x.ProcurementVendorQuotationId == id && x.IsActive)
                .ToListAsync(cancellationToken);
            if (items.Count == 0 || items.Any(x => x.Quantity <= 0 || x.UnitPrice <= 0))
            {
                TempData["ErrorMessage"] = "所有報價品項都必須填寫大於 0 的數量與未稅單價。";
                return RedirectToAction(nameof(Details), new { id });
            }
            if (!quotation.ValidUntilDate.HasValue || quotation.ValidUntilDate.Value.Date < quotation.QuotationDate.Date)
            {
                TempData["ErrorMessage"] = "請填寫有效且不早於報價日期的報價有效期限。";
                return RedirectToAction(nameof(Details), new { id });
            }
            if (string.IsNullOrWhiteSpace(quotation.CurrencyCode) || quotation.TotalAmount <= 0)
            {
                TempData["ErrorMessage"] = "幣別與報價金額不完整，請先編輯報價。";
                return RedirectToAction(nameof(Details), new { id });
            }
            if (string.IsNullOrWhiteSpace(quotation.PaymentTermCode) ||
                string.IsNullOrWhiteSpace(quotation.DeliveryTermCode) ||
                string.IsNullOrWhiteSpace(quotation.WarrantyTermCode))
            {
                TempData["ErrorMessage"] = "付款條件、交貨條件與保固條件尚未完整，請先編輯報價。";
                return RedirectToAction(nameof(Details), new { id });
            }
            if (items.Any(x =>
                    x.UnitPrice != decimal.Truncate(x.UnitPrice) ||
                    x.DiscountAmount != decimal.Truncate(x.DiscountAmount)) ||
                quotation.DiscountAmount != decimal.Truncate(quotation.DiscountAmount) ||
                quotation.FreightAmount != decimal.Truncate(quotation.FreightAmount))
            {
                TempData["ErrorMessage"] = "價格與金額必須為整數，請先編輯報價。";
                return RedirectToAction(nameof(Details), new { id });
            }
            var attachmentCount = await _db.ProcurementVendorQuotationAttachments.CountAsync(
                x => x.ProcurementVendorQuotationId == id && x.IsActive, cancellationToken);
            if (!_environment.IsDevelopment() && attachmentCount == 0)
            {
                TempData["ErrorMessage"] = "正式送出前，請至少上傳一個廠商報價單檔案。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(currentUserId)) return Challenge();
            var now = DateTime.UtcNow;
            quotation.Status = ProcurementVendorQuotationStatusCodes.Submitted;
            quotation.SubmittedById = currentUserId;
            quotation.SubmittedAt = now;
            quotation.UpdatedById = currentUserId;
            quotation.UpdatedAt = now;
            AddStatusLog(context, "SubmitVendorQuotation", "收到廠商報價",
                $"{context.VendorName} 報價 {quotation.QuotationNo} 已正式登錄；含稅總額 {quotation.TotalAmount:N0} {quotation.CurrencyCode}。", currentUserId, now);

            await _db.SaveChangesAsync(cancellationToken);

            var activeInquiryVendorIds = await _db.ProcurementInquiryVendors.AsNoTracking()
                .Where(x => x.ProcurementInquiryId == context.InquiryId && x.IsActive)
                .Select(x => x.Id)
                .ToListAsync(cancellationToken);

            var submittedVendorCount = await _db.ProcurementVendorQuotations.AsNoTracking()
                .Where(x => activeInquiryVendorIds.Contains(x.ProcurementInquiryVendorId)
                            && x.IsActive
                            && x.Status == ProcurementVendorQuotationStatusCodes.Submitted)
                .Select(x => x.ProcurementInquiryVendorId)
                .Distinct()
                .CountAsync(cancellationToken);

            var allVendorsSubmitted = activeInquiryVendorIds.Count > 0
                                      && submittedVendorCount == activeInquiryVendorIds.Count;

            if (allVendorsSubmitted)
            {
                var inquiry = await _db.ProcurementInquiries
                    .FirstOrDefaultAsync(x => x.Id == context.InquiryId && x.IsActive, cancellationToken);
                var procurementCase = await _db.ProcurementCases
                    .FirstOrDefaultAsync(x => x.Id == context.ProcurementCaseId && x.IsActive, cancellationToken);

                if (inquiry != null && inquiry.Status == ProcurementInquiryStatusCodes.Issued)
                {
                    inquiry.Status = ProcurementInquiryStatusCodes.QuotationCompleted;
                    inquiry.UpdatedById = currentUserId;
                    inquiry.UpdatedAt = now;
                }

                if (procurementCase != null && procurementCase.Status == ProcurementCaseStatusCodes.Quotation)
                {
                    var oldCaseStatus = procurementCase.Status;
                    procurementCase.Status = ProcurementCaseStatusCodes.Comparison;
                    procurementCase.UpdatedById = currentUserId;
                    procurementCase.UpdatedAt = now;

                    _db.StatusLogs.Add(new StatusLog
                    {
                        DocType = "PROCUREMENT_CASE",
                        DocId = procurementCase.Id,
                        OldStatus = oldCaseStatus,
                        NewStatus = procurementCase.Status,
                        Action = "CompleteInquiryQuotations",
                        StepName = "報價完成",
                        ChangedById = currentUserId,
                        ChangedAt = now,
                        Remark = $"第 {context.InquiryNo} 輪詢價共 {activeInquiryVendorIds.Count} 家廠商，已全部完成正式報價，案件進入比價／議價。"
                    });
                }

                await _db.SaveChangesAsync(cancellationToken);
            }

            TempData["SuccessMessage"] = allVendorsSubmitted
                ? $"廠商報價 {quotation.QuotationNo} 已正式送出；本輪全部廠商均已報價，案件已進入比價／議價。"
                : $"廠商報價 {quotation.QuotationNo} 已正式送出並鎖定（{submittedVendorCount}/{activeInquiryVendorIds.Count} 家已報價）。";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost("{id:int}/Attachments")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(200_000_000)]
        public async Task<IActionResult> UploadAttachment(
            int id,
            List<IFormFile>? uploadFiles,
            string? description,
            CancellationToken cancellationToken)
        {
            var quotation = await _db.ProcurementVendorQuotations.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (quotation == null) return NotFound();
            var context = await BuildContextAsync(quotation.ProcurementInquiryVendorId, cancellationToken);
            if (context == null) return NotFound();
            if (!context.CanProcess) return Forbid();
            if (quotation.Status != ProcurementVendorQuotationStatusCodes.Draft)
            {
                TempData["ErrorMessage"] = "報價已正式送出，無法再上傳附件。";
                return RedirectToAction(nameof(Details), new { id });
            }
            var files = ActiveFiles(uploadFiles);
            var validationError = GetAttachmentValidationError(files);
            if (validationError != null)
            {
                TempData["ErrorMessage"] = validationError;
                return RedirectToAction(nameof(Details), new { id });
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(currentUserId)) return Challenge();
            await UploadAttachmentsAsync(id, files, currentUserId, cancellationToken, description);
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = $"已上傳 {files.Count} 個報價檔案。";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpGet("{id:int}/Attachments/{attachmentId:int}")]
        public async Task<IActionResult> DownloadAttachment(int id, int attachmentId, CancellationToken cancellationToken)
        {
            var file = await (
                from attachment in _db.ProcurementVendorQuotationAttachments.AsNoTracking()
                join master in _db.FileMasters.AsNoTracking() on attachment.FileMasterId equals master.Id
                where attachment.Id == attachmentId
                      && attachment.ProcurementVendorQuotationId == id
                      && attachment.IsActive && master.IsActive && master.IsDownloadable
                select master).FirstOrDefaultAsync(cancellationToken);
            if (file == null) return NotFound();
            var result = await _fileStorage.DownloadAsync(
                file.ObjectName,
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                HttpContext.Connection.RemoteIpAddress?.ToString(),
                Request.Headers.UserAgent.ToString(),
                cancellationToken);
            return File(result.Content, result.ContentType, file.DisplayName ?? file.OriginalFileName);
        }

        [HttpPost("{id:int}/Attachments/{attachmentId:int}/Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAttachment(int id, int attachmentId, CancellationToken cancellationToken)
        {
            var attachment = await _db.ProcurementVendorQuotationAttachments
                .FirstOrDefaultAsync(x => x.Id == attachmentId && x.ProcurementVendorQuotationId == id && x.IsActive, cancellationToken);
            if (attachment == null) return NotFound();
            var quotation = await _db.ProcurementVendorQuotations.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            if (quotation == null) return NotFound();
            var context = await BuildContextAsync(quotation.ProcurementInquiryVendorId, cancellationToken);
            if (context == null) return NotFound();
            if (!context.CanProcess) return Forbid();
            if (quotation.Status != ProcurementVendorQuotationStatusCodes.Draft)
            {
                TempData["ErrorMessage"] = "報價已正式送出，無法再移除附件。";
                return RedirectToAction(nameof(Details), new { id });
            }
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(currentUserId)) return Challenge();

            var file = await _db.FileMasters.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == attachment.FileMasterId && x.IsActive, cancellationToken);
            if (file != null) await _fileStorage.DeleteAsync(file.ObjectName, currentUserId, cancellationToken);
            attachment.IsActive = false;
            attachment.DeletedById = currentUserId;
            attachment.DeletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            TempData["SuccessMessage"] = "報價附件已移除。";
            return RedirectToAction(nameof(Details), new { id });
        }

        private static List<IFormFile> ActiveFiles(IEnumerable<IFormFile>? uploadFiles)
        {
            return (uploadFiles ?? Array.Empty<IFormFile>())
                .Where(x => x.Length > 0)
                .ToList();
        }

        private static string? GetAttachmentValidationError(IReadOnlyCollection<IFormFile> files)
        {
            if (files.Count == 0)
                return "請至少選擇一個廠商報價單檔案。";
            if (files.Count > MaxAttachmentCount)
                return $"一次最多上傳 {MaxAttachmentCount} 個檔案。";
            if (files.Any(x => x.Length > MaxAttachmentSizeBytes))
                return "單一檔案不得超過 20 MB。";
            if (files.Any(x => !AllowedExtensions.Contains(Path.GetExtension(x.FileName))))
                return "檔案僅支援 PDF、Excel、Word、JPG、PNG。";
            return null;
        }

        private void ValidateAttachmentFiles(IEnumerable<IFormFile>? uploadFiles)
        {
            var files = ActiveFiles(uploadFiles);
            if (files.Count == 0) return;
            var validationError = GetAttachmentValidationError(files);
            if (validationError != null)
                ModelState.AddModelError("uploadFiles", validationError);
        }

        private async Task UploadAttachmentsAsync(
            int quotationId,
            IEnumerable<IFormFile>? uploadFiles,
            string currentUserId,
            CancellationToken cancellationToken,
            string? description = null)
        {
            var files = ActiveFiles(uploadFiles);
            if (files.Count == 0) return;

            var nextOrder = await _db.ProcurementVendorQuotationAttachments
                .Where(x => x.ProcurementVendorQuotationId == quotationId)
                .Select(x => (int?)x.SortOrder)
                .MaxAsync(cancellationToken) ?? 0;
            var now = DateTime.UtcNow;
            foreach (var file in files)
            {
                await using var stream = file.OpenReadStream();
                var upload = await _fileStorage.UploadAsync(new FileUploadRequestDto
                {
                    Content = stream,
                    OriginalFileName = file.FileName,
                    DisplayName = file.FileName,
                    ContentType = file.ContentType,
                    FileSizeBytes = file.Length,
                    Prefix = $"procurement/vendor-quotations/{quotationId}/",
                    ModuleCode = "PROCUREMENT",
                    ReferenceType = "VENDOR_QUOTATION",
                    ReferenceId = quotationId.ToString(),
                    FileCategory = "quotation",
                    Description = NullIfWhiteSpace(description),
                    AccessScope = "PRIVATE",
                    IsPublic = false,
                    IsDownloadable = true,
                    UserId = currentUserId
                }, cancellationToken);
                nextOrder += 10;
                _db.ProcurementVendorQuotationAttachments.Add(new ProcurementVendorQuotationAttachment
                {
                    ProcurementVendorQuotationId = quotationId,
                    FileMasterId = upload.FileMasterId,
                    Description = NullIfWhiteSpace(description),
                    SortOrder = nextOrder,
                    IsActive = true,
                    CreatedById = currentUserId,
                    CreatedAt = now
                });
            }
        }

        private async Task<List<ProcurementVendorQuotationAttachmentViewModel>> BuildAttachmentViewModelsAsync(
            int quotationId,
            CancellationToken cancellationToken)
        {
            return await (
                from attachment in _db.ProcurementVendorQuotationAttachments.AsNoTracking()
                join file in _db.FileMasters.AsNoTracking() on attachment.FileMasterId equals file.Id
                where attachment.ProcurementVendorQuotationId == quotationId
                      && attachment.IsActive
                      && file.IsActive
                orderby attachment.SortOrder, attachment.Id
                select new ProcurementVendorQuotationAttachmentViewModel
                {
                    Id = attachment.Id,
                    FileMasterId = file.Id,
                    FileName = file.DisplayName ?? file.OriginalFileName,
                    Description = attachment.Description,
                    FileSizeBytes = file.FileSizeBytes,
                    CreatedAt = attachment.CreatedAt
                }).ToListAsync(cancellationToken);
        }

        private async Task<ProcurementVendorQuotationContextViewModel?> BuildContextAsync(
            int inquiryVendorId,
            CancellationToken cancellationToken)
        {
            var row = await (
                from iv in _db.ProcurementInquiryVendors.AsNoTracking()
                join inquiry in _db.ProcurementInquiries.AsNoTracking() on iv.ProcurementInquiryId equals inquiry.Id
                join pc in _db.ProcurementCases.AsNoTracking() on inquiry.ProcurementCaseId equals pc.Id
                where iv.Id == inquiryVendorId && iv.IsActive && inquiry.IsActive && pc.IsActive
                select new
                {
                    iv.Id,
                    iv.VendorCodeSnapshot,
                    iv.VendorNameSnapshot,
                    iv.ContactPersonSnapshot,
                    iv.ContactPhoneSnapshot,
                    iv.ContactEmailSnapshot,
                    InquiryId = inquiry.Id,
                    inquiry.InquiryNo,
                    InquiryStatus = inquiry.Status,
                    ProcurementCaseId = pc.Id,
                    pc.ProcurementNo,
                    pc.BuyerUserId,
                    CaseStatus = pc.Status
                }).FirstOrDefaultAsync(cancellationToken);
            if (row == null) return null;

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var hasPermission = (await _authorizationService.AuthorizeAsync(
                User, null, ProjectPermissionCodes.ProcessProcurementCases)).Succeeded;
            var inquiryAllowsQuotation = row.InquiryStatus == ProcurementInquiryStatusCodes.Issued;
            var caseAllowsQuotation = row.CaseStatus is ProcurementCaseStatusCodes.Quotation or ProcurementCaseStatusCodes.Comparison;
            var canProcess = hasPermission && inquiryAllowsQuotation && caseAllowsQuotation &&
                (User.IsInRole("SYSTEM_ADMINISTRATOR") ||
                 (!string.IsNullOrWhiteSpace(currentUserId) &&
                  string.Equals(currentUserId, row.BuyerUserId, StringComparison.OrdinalIgnoreCase)));
            return new ProcurementVendorQuotationContextViewModel
            {
                ProcurementCaseId = row.ProcurementCaseId,
                ProcurementNo = row.ProcurementNo,
                InquiryId = row.InquiryId,
                InquiryNo = row.InquiryNo,
                InquiryVendorId = row.Id,
                InquiryStatus = row.InquiryStatus,
                VendorCode = row.VendorCodeSnapshot,
                VendorName = row.VendorNameSnapshot,
                ContactPerson = row.ContactPersonSnapshot,
                ContactPhone = row.ContactPhoneSnapshot,
                ContactEmail = row.ContactEmailSnapshot,
                CanProcess = canProcess
            };
        }

        private async Task<List<ProcurementVendorQuotationItemEditViewModel>> BuildItemOptionsAsync(
            int inquiryId,
            int? quotationId,
            CancellationToken cancellationToken)
        {
            var quoteItems = quotationId.HasValue
                ? await _db.ProcurementVendorQuotationItems.AsNoTracking()
                    .Where(x => x.ProcurementVendorQuotationId == quotationId.Value && x.IsActive)
                    .ToDictionaryAsync(x => x.ProcurementInquiryItemId, cancellationToken)
                : new Dictionary<int, ProcurementVendorQuotationItem>();
            var inquiryItems = await _db.ProcurementInquiryItems.AsNoTracking()
                .Where(x => x.ProcurementInquiryId == inquiryId && x.IsActive)
                .OrderBy(x => x.LineNo).ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);
            return inquiryItems.Select(x =>
            {
                quoteItems.TryGetValue(x.Id, out var quoted);
                return new ProcurementVendorQuotationItemEditViewModel
                {
                    ProcurementInquiryItemId = x.Id,
                    LineNo = x.LineNo,
                    Description = x.DescriptionSnapshot,
                    Spec = x.SpecSnapshot,
                    Unit = x.UnitSnapshot,
                    Quantity = quoted?.Quantity ?? x.Quantity,
                    UnitPrice = quoted?.UnitPrice ?? 0,
                    DiscountAmount = quoted?.DiscountAmount ?? 0,
                    ExpectedDeliveryDate = quoted?.ExpectedDeliveryDate,
                    BrandModel = quoted?.BrandModel,
                    Remark = quoted?.Remark
                };
            }).ToList();
        }

        private async Task<List<ProcurementVendorQuotationItemEditViewModel>> MergeItemOptionsAsync(
            int inquiryId,
            List<ProcurementVendorQuotationItemEditViewModel>? postedItems,
            CancellationToken cancellationToken)
        {
            var options = await BuildItemOptionsAsync(inquiryId, null, cancellationToken);
            var posted = (postedItems ?? new()).ToDictionary(x => x.ProcurementInquiryItemId);
            foreach (var option in options)
            {
                if (!posted.TryGetValue(option.ProcurementInquiryItemId, out var value)) continue;
                option.Quantity = value.Quantity;
                option.UnitPrice = value.UnitPrice;
                option.DiscountAmount = value.DiscountAmount;
                option.ExpectedDeliveryDate = value.ExpectedDeliveryDate;
                option.BrandModel = value.BrandModel;
                option.Remark = value.Remark;
            }
            return options;
        }

        private void NormalizeAndValidate(ProcurementVendorQuotationEditViewModel model)
        {
            model.CurrencyCode = (model.CurrencyCode ?? string.Empty).Trim().ToUpperInvariant();
            model.PaymentTermCode = NullIfWhiteSpace(model.PaymentTermCode);
            model.PaymentTermText = NullIfWhiteSpace(model.PaymentTermText);
            model.DeliveryTermCode = NullIfWhiteSpace(model.DeliveryTermCode);
            model.DeliveryTermText = NullIfWhiteSpace(model.DeliveryTermText);
            model.WarrantyTermCode = NullIfWhiteSpace(model.WarrantyTermCode);
            model.WarrantyText = NullIfWhiteSpace(model.WarrantyText);
            model.VendorRemark = NullIfWhiteSpace(model.VendorRemark);
            model.InternalRemark = NullIfWhiteSpace(model.InternalRemark);
            model.Items ??= new();
            if (model.ValidUntilDate.HasValue && model.ValidUntilDate.Value.Date < model.QuotationDate.Date)
                ModelState.AddModelError(nameof(model.ValidUntilDate), "報價有效期限不得早於報價日期。");
            if (model.Items.Count == 0)
                ModelState.AddModelError(nameof(model.Items), "報價必須包含至少一項品項。");
            for (var index = 0; index < model.Items.Count; index++)
            {
                var item = model.Items[index];
                item.BrandModel = NullIfWhiteSpace(item.BrandModel);
                item.Remark = NullIfWhiteSpace(item.Remark);
                if (item.Quantity <= 0)
                    ModelState.AddModelError($"Items[{index}].Quantity", "報價數量必須大於 0。");
                if (item.UnitPrice <= 0)
                    ModelState.AddModelError($"Items[{index}].UnitPrice", "未稅單價必須大於 0。");
                else if (item.UnitPrice != decimal.Truncate(item.UnitPrice))
                    ModelState.AddModelError($"Items[{index}].UnitPrice", "未稅單價請輸入整數。");
                if (item.DiscountAmount != decimal.Truncate(item.DiscountAmount))
                    ModelState.AddModelError($"Items[{index}].DiscountAmount", "品項折讓請輸入整數。");
                if (item.DiscountAmount > item.Quantity * item.UnitPrice)
                    ModelState.AddModelError($"Items[{index}].DiscountAmount", "品項折讓不得大於原始品項金額。");
            }
            if (model.DiscountAmount != decimal.Truncate(model.DiscountAmount))
                ModelState.AddModelError(nameof(model.DiscountAmount), "整單折讓請輸入整數。");
            if (model.FreightAmount != decimal.Truncate(model.FreightAmount))
                ModelState.AddModelError(nameof(model.FreightAmount), "運費／其他費用請輸入整數。");
        }

        private async Task ValidateItemsAsync(
            int inquiryId,
            ProcurementVendorQuotationEditViewModel model,
            CancellationToken cancellationToken)
        {
            var validIds = await _db.ProcurementInquiryItems.AsNoTracking()
                .Where(x => x.ProcurementInquiryId == inquiryId && x.IsActive)
                .Select(x => x.Id)
                .ToListAsync(cancellationToken);
            var postedIds = model.Items.Select(x => x.ProcurementInquiryItemId).Distinct().ToList();
            if (postedIds.Count != validIds.Count || postedIds.Except(validIds).Any() || validIds.Except(postedIds).Any())
                ModelState.AddModelError(nameof(model.Items), "報價品項與詢價單不一致，請重新載入頁面。");
        }

        private async Task LoadTermOptionsAsync(
            ProcurementVendorQuotationEditViewModel model,
            CancellationToken cancellationToken)
        {
            var codes = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.IsActive &&
                    (x.CodeType == "PROCUREMENT_PAYMENT_TERM" ||
                     x.CodeType == "PROCUREMENT_DELIVERY_TERM" ||
                     x.CodeType == "PROCUREMENT_WARRANTY_TERM"))
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .ToListAsync(cancellationToken);

            ViewBag.PaymentTermOptions = codes
                .Where(x => x.CodeType == "PROCUREMENT_PAYMENT_TERM")
                .Select(x => new SelectListItem(x.Name, x.Code, x.Code == model.PaymentTermCode))
                .ToList();
            ViewBag.DeliveryTermOptions = codes
                .Where(x => x.CodeType == "PROCUREMENT_DELIVERY_TERM")
                .Select(x => new SelectListItem(x.Name, x.Code, x.Code == model.DeliveryTermCode))
                .ToList();
            ViewBag.WarrantyTermOptions = codes
                .Where(x => x.CodeType == "PROCUREMENT_WARRANTY_TERM")
                .Select(x => new SelectListItem(x.Name, x.Code, x.Code == model.WarrantyTermCode))
                .ToList();
        }

        private async Task ResolveTermCodesAsync(
            ProcurementVendorQuotationEditViewModel model,
            CancellationToken cancellationToken)
        {
            var codes = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.IsActive &&
                    (x.CodeType == "PROCUREMENT_PAYMENT_TERM" ||
                     x.CodeType == "PROCUREMENT_DELIVERY_TERM" ||
                     x.CodeType == "PROCUREMENT_WARRANTY_TERM"))
                .ToListAsync(cancellationToken);

            model.PaymentTermText = ResolveTermName(
                codes, "PROCUREMENT_PAYMENT_TERM", model.PaymentTermCode, nameof(model.PaymentTermCode));
            model.DeliveryTermText = ResolveTermName(
                codes, "PROCUREMENT_DELIVERY_TERM", model.DeliveryTermCode, nameof(model.DeliveryTermCode));
            model.WarrantyText = ResolveTermName(
                codes, "PROCUREMENT_WARRANTY_TERM", model.WarrantyTermCode, nameof(model.WarrantyTermCode));
        }

        private string? ResolveTermName(
            IEnumerable<CommonCode> codes,
            string codeType,
            string? selectedCode,
            string fieldName)
        {
            if (string.IsNullOrWhiteSpace(selectedCode)) return null;
            var option = codes.FirstOrDefault(x =>
                x.CodeType == codeType &&
                string.Equals(x.Code, selectedCode, StringComparison.OrdinalIgnoreCase));
            if (option != null) return option.Name;
            ModelState.AddModelError(fieldName, "選取的條件已停用或不存在，請重新選擇。");
            return null;
        }

        private static void ApplyHeader(
            ProcurementVendorQuotation quotation,
            ProcurementVendorQuotationEditViewModel model,
            string currentUserId,
            DateTime now)
        {
            var subtotal = model.Items.Sum(x => Math.Max(0, x.LineAmount));
            var taxableAmount = Math.Max(0, subtotal - model.DiscountAmount + model.FreightAmount);
            var taxAmount = Math.Round(taxableAmount * model.TaxRate, 2, MidpointRounding.AwayFromZero);
            quotation.QuotationDate = model.QuotationDate.Date;
            quotation.ValidUntilDate = model.ValidUntilDate?.Date;
            quotation.CurrencyCode = model.CurrencyCode;
            quotation.TaxRate = model.TaxRate;
            quotation.SubtotalAmount = subtotal;
            quotation.DiscountAmount = model.DiscountAmount;
            quotation.FreightAmount = model.FreightAmount;
            quotation.TaxAmount = taxAmount;
            quotation.TotalAmount = taxableAmount + taxAmount;
            quotation.ExpectedDeliveryDate = model.ExpectedDeliveryDate?.Date;
            quotation.LeadTimeDays = model.LeadTimeDays;
            quotation.PaymentTermCode = model.PaymentTermCode;
            quotation.PaymentTermText = model.PaymentTermText;
            quotation.DeliveryTermCode = model.DeliveryTermCode;
            quotation.DeliveryTermText = model.DeliveryTermText;
            quotation.WarrantyTermCode = model.WarrantyTermCode;
            quotation.WarrantyText = model.WarrantyText;
            quotation.VendorRemark = model.VendorRemark;
            quotation.InternalRemark = model.InternalRemark;
            quotation.UpdatedById = currentUserId;
            quotation.UpdatedAt = now;
        }

        private void AddItems(int quotationId, IEnumerable<ProcurementVendorQuotationItemEditViewModel> items, DateTime now)
        {
            _db.ProcurementVendorQuotationItems.AddRange(items.Select(x => new ProcurementVendorQuotationItem
            {
                ProcurementVendorQuotationId = quotationId,
                ProcurementInquiryItemId = x.ProcurementInquiryItemId,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice,
                DiscountAmount = x.DiscountAmount,
                LineAmount = Math.Max(0, x.LineAmount),
                ExpectedDeliveryDate = x.ExpectedDeliveryDate?.Date,
                BrandModel = x.BrandModel,
                Remark = x.Remark,
                IsActive = true,
                CreatedAt = now
            }));
        }

        private void AddStatusLog(
            ProcurementVendorQuotationContextViewModel context,
            string action,
            string stepName,
            string remark,
            string currentUserId,
            DateTime now)
        {
            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROCUREMENT_CASE",
                DocId = context.ProcurementCaseId,
                OldStatus = ProcurementCaseStatusCodes.Quotation,
                NewStatus = ProcurementCaseStatusCodes.Quotation,
                Action = action,
                StepName = stepName,
                ChangedById = currentUserId,
                ChangedAt = now,
                Remark = remark
            });
        }

        private async Task<string> BuildQuotationNoAsync(
            ProcurementVendorQuotationContextViewModel context,
            CancellationToken cancellationToken)
        {
            var vendorCode = new string((context.VendorCode ?? $"V{context.InquiryVendorId}")
                .Where(char.IsLetterOrDigit).ToArray());
            if (string.IsNullOrWhiteSpace(vendorCode)) vendorCode = $"V{context.InquiryVendorId}";
            var rawBaseNo = $"QT-{context.InquiryNo}-{vendorCode}";
            var baseNo = rawBaseNo.Length <= 94 ? rawBaseNo : rawBaseNo[..94];
            var candidate = baseNo;
            var serial = 1;
            while (await _db.ProcurementVendorQuotations.AsNoTracking()
                       .AnyAsync(x => x.QuotationNo == candidate, cancellationToken))
                candidate = $"{baseNo}-{++serial:00}";
            return candidate;
        }

        private async Task<Dictionary<string, string>> ResolveUserNamesAsync(
            IEnumerable<string?> userIds,
            CancellationToken cancellationToken)
        {
            var ids = userIds.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).Distinct().ToList();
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

        private static string? GetName(IReadOnlyDictionary<string, string> names, string? userId) =>
            string.IsNullOrWhiteSpace(userId) ? null : names.GetValueOrDefault(userId, userId);

        private static string? NullIfWhiteSpace(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
