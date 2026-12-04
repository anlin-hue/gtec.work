using System.Security.Claims;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.ElectronicForms.Models;
using GTec.Procurix.Web.Infrastructure.Numbering;
using GTec.Procurix.Web.Models.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.ElectronicForms.Controllers;

[Area("ElectronicForms")]
[Authorize]
public class PaymentRequestsController : Controller
{
    private const string PaymentReferenceType = "ELECTRONIC_PAYMENT_REQUEST";
    private const string SignedPaymentFileCategory = "SIGNED_PAYMENT_REQUEST";
    private const long MaxSignedPaymentFileSizeBytes = 20_000_000;
    private static readonly HashSet<string> AllowedSignedPaymentExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf"
    };

    private readonly ApplicationDbContext _db;
    private readonly IFileStorageAppService _fileStorage;

    public PaymentRequestsController(ApplicationDbContext db, IFileStorageAppService fileStorage)
    {
        _db = db;
        _fileStorage = fileStorage;
    }

    public async Task<IActionResult> Index(string? keyword, string? status, int pageIndex = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        keyword = keyword?.Trim();
        status = status?.Trim();
        pageIndex = Math.Max(1, pageIndex);
        pageSize = new[] { 10, 20, 50, 100 }.Contains(pageSize) ? pageSize : 20;

        var query = _db.ElectronicPaymentRequests.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(x => x.RequestNo.Contains(keyword) || x.PaymentTarget.Contains(keyword) || (x.DepartmentProjectCode != null && x.DepartmentProjectCode.Contains(keyword)));
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status);

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        pageIndex = Math.Min(pageIndex, totalPages);

        var items = await query.OrderByDescending(x => x.RequestDate).ThenByDescending(x => x.Id)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new ElectronicPaymentRequestListItemViewModel
            {
                Id = x.Id, RequestNo = x.RequestNo, RequestDate = x.RequestDate,
                DepartmentProjectCode = x.DepartmentProjectCode ?? "-", PaymentTarget = x.PaymentTarget,
                CurrencyCode = x.CurrencyCode, Amount = x.Amount, Status = x.Status
            }).ToListAsync(cancellationToken);

        return View(new ElectronicPaymentRequestIndexViewModel
        {
            Keyword = keyword, Status = status, PageIndex = pageIndex, PageSize = pageSize, TotalCount = totalCount, Items = items
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken = default)
    {
        var model = new ElectronicPaymentRequestCreateViewModel { RequestDate = DateTime.UtcNow.AddHours(8).Date };
        await PrepareCreateViewDataAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ElectronicPaymentRequestCreateViewModel model, CancellationToken cancellationToken = default)
    {
        model.Items = (model.Items ?? new()).Where(x => !string.IsNullOrWhiteSpace(x.Description)).ToList();
        if (model.Items.Count == 0) ModelState.AddModelError("Items", "至少需要一筆請款明細。");

        var accountingType = (model.DepartmentProjectType ?? string.Empty).Trim().ToUpperInvariant();
        var accountingCode = model.DepartmentProjectCode?.Trim() ?? string.Empty;
        if (accountingType == "PROJECT" && !string.IsNullOrWhiteSpace(accountingCode))
        {
            var exists = await _db.Projects.AsNoTracking().AnyAsync(x => x.IsActive && x.ProjectNo == accountingCode, cancellationToken);
            if (!exists) ModelState.AddModelError(nameof(model.DepartmentProjectCode), "所選專案不存在或已停用，請重新選取。");
        }
        else if (accountingType == "COST_CENTER" && !string.IsNullOrWhiteSpace(accountingCode))
        {
            var exists = await _db.CommonCodes.AsNoTracking().AnyAsync(x =>
                x.IsActive && x.CodeType == "COST_CENTER" && x.Code == accountingCode,
                cancellationToken);
            if (!exists) ModelState.AddModelError(nameof(model.DepartmentProjectCode), "所選成本中心不存在或已停用，請重新選取。");
        }
        else if (accountingType != "PROJECT" && accountingType != "COST_CENTER")
        {
            ModelState.AddModelError(nameof(model.DepartmentProjectType), "請選擇專案編號或成本中心。");
        }

        if (!string.IsNullOrWhiteSpace(model.CurrencyCode))
        {
            var currency = model.CurrencyCode.Trim().ToUpperInvariant();
            var exists = await _db.Currencies.AsNoTracking().AnyAsync(x => x.IsActive && x.CurrencyCode == currency, cancellationToken);
            if (!exists) ModelState.AddModelError(nameof(model.CurrencyCode), "所選幣別不存在或已停用。");
        }

        if (!ModelState.IsValid) { await PrepareCreateViewDataAsync(model, cancellationToken); return View(model); }

        var now = DateTime.UtcNow; var localNow = now.AddHours(8);
        var requestNo = await DailyDocumentNumberGenerator.NextAsync(_db, "PAY", "PAY", localNow, cancellationToken);
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var entity = new ElectronicPaymentRequest
        {
            RequestNo = requestNo, RequestType = "GENERAL", DepartmentProjectCode = model.DepartmentProjectCode?.Trim(),
            PaymentTarget = model.PaymentTarget.Trim(), RequestDate = model.RequestDate.Date,
            CurrencyCode = string.IsNullOrWhiteSpace(model.CurrencyCode) ? "TWD" : model.CurrencyCode.Trim().ToUpperInvariant(),
            Status = ElectronicPaymentRequestStatusCodes.Draft, Remark = model.Remark?.Trim(), CreatedById = userId, CreatedAt = now
        };
        var lineNo = 1;
        foreach (var item in model.Items)
        {
            var amount = decimal.Round(item.Quantity * item.UnitPrice, 2, MidpointRounding.AwayFromZero);
            entity.Items.Add(new ElectronicPaymentRequestItem
            {
                LineNo = lineNo++, Description = item.Description!.Trim(), Spec = item.Spec?.Trim(), Unit = item.Unit?.Trim(),
                Quantity = decimal.Round(item.Quantity, 2, MidpointRounding.AwayFromZero), UnitPrice = item.UnitPrice, Amount = amount, Remark = item.Remark?.Trim()
            });
        }
        entity.Amount = entity.Items.Sum(x => x.Amount);
        _db.ElectronicPaymentRequests.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        _db.StatusLogs.Add(new StatusLog
        {
            DocType = PaymentReferenceType, DocId = entity.Id, OldStatus = ElectronicPaymentRequestStatusCodes.Draft, NewStatus = ElectronicPaymentRequestStatusCodes.Draft,
            Action = "Create", StepName = "請款", ChangedById = userId, ChangedAt = now, Remark = $"建立一般請款單 {entity.RequestNo}，金額 {entity.CurrencyCode} {entity.Amount:N0}。"
        });
        await _db.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = $"已建立一般請款單 {entity.RequestNo}。";
        return RedirectToAction(nameof(Details), new { id = entity.Id });
    }


    [HttpGet]
    public async Task<IActionResult> UnitLookup(CancellationToken cancellationToken = default)
    {
        var units = await _db.Units.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.UnitName)
            .ThenBy(x => x.UnitCode)
            .Select(x => new { code = x.UnitCode, name = x.UnitName })
            .ToListAsync(cancellationToken);
        return Json(units);
    }

    [HttpGet]
    public async Task<IActionResult> ProjectAccountingLookup(string? keyword, CancellationToken cancellationToken = default)
    {
        keyword = keyword?.Trim() ?? string.Empty;
        var projects = await _db.Projects.AsNoTracking()
            .Where(x => x.IsActive && (keyword == "" || x.ProjectNo.Contains(keyword) || x.ProjectNameCN.Contains(keyword)))
            .OrderByDescending(x => x.ProjectNo).Take(30)
            .Select(x => new { id = x.ProjectNo, code = x.ProjectNo, text = x.ProjectNameCN, meta = "專案" })
            .ToListAsync(cancellationToken);
        return Json(projects);
    }

    [HttpGet]
    public async Task<IActionResult> CostCenterLookup(string? keyword, CancellationToken cancellationToken = default)
    {
        keyword = keyword?.Trim() ?? string.Empty;
        var rows = await _db.CommonCodes.AsNoTracking()
            .Where(x => x.IsActive && x.CodeType == "COST_CENTER" &&
                (keyword == "" || x.Code.Contains(keyword) || x.Name.Contains(keyword)))
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Code).Take(30)
            .Select(x => new { id = x.Code, code = x.Code, text = x.Name, meta = "成本中心" })
            .ToListAsync(cancellationToken);
        return Json(rows);
    }

    [HttpGet]
    public async Task<IActionResult> PaymentTargetLookup(string? keyword, CancellationToken cancellationToken = default)
    {
        keyword = keyword?.Trim() ?? string.Empty;
        var vendors = await _db.Vendors.AsNoTracking()
            .Where(x => x.IsActive && (keyword == "" || (x.VendorCode != null && x.VendorCode.Contains(keyword)) || x.VendorName.Contains(keyword) || x.ShortName.Contains(keyword)))
            .OrderBy(x => x.SortOrder).ThenBy(x => x.VendorCode).Take(30)
            .Select(x => new { id = "V:" + x.Id, code = "", text = string.IsNullOrWhiteSpace(x.ShortName) ? x.VendorName : x.ShortName, meta = "廠商｜" + (x.VendorCode ?? "") + "｜" + x.VendorName })
            .ToListAsync(cancellationToken);
        var employees = await _db.Employees.AsNoTracking()
            .Where(x => x.IsActive && (keyword == "" || (x.EmployeeNo != null && x.EmployeeNo.Contains(keyword)) || x.DisplayName.Contains(keyword) || x.Email.Contains(keyword)))
            .OrderBy(x => x.DisplayName).Take(20)
            .Select(x => new { id = "E:" + x.Id, code = "", text = x.DisplayName, meta = "員工｜" + (x.EmployeeNo ?? "") + "｜" + x.Email })
            .ToListAsync(cancellationToken);
        return Json(vendors.Concat(employees).Take(30));
    }

    private async Task PrepareCreateViewDataAsync(ElectronicPaymentRequestCreateViewModel model, CancellationToken cancellationToken)
    {
        var currencies = await _db.Currencies.AsNoTracking().Where(x => x.IsActive)
            .OrderByDescending(x => x.IsBaseCurrency).ThenBy(x => x.SortOrder).ThenBy(x => x.CurrencyCode)
            .Select(x => new SelectListItem($"{x.CurrencyCode}｜{x.CurrencyName}", x.CurrencyCode, x.CurrencyCode == model.CurrencyCode))
            .ToListAsync(cancellationToken);
        if (currencies.Count == 0) currencies.Add(new SelectListItem("TWD｜新台幣", "TWD", true));
        ViewBag.CurrencyOptions = currencies;

        var costCenters = await _db.CommonCodes.AsNoTracking()
            .Where(x => x.IsActive && x.CodeType == "COST_CENTER")
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Code)
            .Select(x => new SelectListItem($"{x.Code}｜{x.Name}", x.Code, model.DepartmentProjectType == "COST_CENTER" && x.Code == model.DepartmentProjectCode))
            .ToListAsync(cancellationToken);
        ViewBag.CostCenterOptions = costCenters;
        ViewBag.DepartmentProjectDisplay = string.IsNullOrWhiteSpace(model.DepartmentProjectCode) ? string.Empty : model.DepartmentProjectCode;
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken = default)
    {
        var returnUrl = Request.Query["returnUrl"].ToString();
        ViewBag.DashboardReturnUrl = Url.IsLocalUrl(returnUrl) && returnUrl.StartsWith("/ElectronicForms/", StringComparison.OrdinalIgnoreCase) ? returnUrl : null;
        var entity = await _db.ElectronicPaymentRequests.AsNoTracking().Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entity == null) return NotFound();
        var historyRows = await _db.StatusLogs.AsNoTracking()
            .Where(x => x.DocType == PaymentReferenceType && x.DocId == id)
            .OrderByDescending(x => x.ChangedAt).ToListAsync(cancellationToken);
        var userNames = await ResolveUserDisplayNamesAsync(historyRows.Select(x => x.ChangedById), cancellationToken);
        return View(new ElectronicPaymentRequestDetailsViewModel
        {
            Id = entity.Id, RequestNo = entity.RequestNo, RequestDate = entity.RequestDate, DepartmentProjectCode = entity.DepartmentProjectCode,
            PaymentTarget = entity.PaymentTarget, CurrencyCode = entity.CurrencyCode, Amount = entity.Amount, Status = entity.Status, Remark = entity.Remark,
            Items = entity.Items.OrderBy(x => x.LineNo).Select(x => new ElectronicPaymentRequestItemDetailsViewModel
            { LineNo = x.LineNo, Description = x.Description, Spec = x.Spec, Unit = x.Unit, Quantity = x.Quantity, UnitPrice = x.UnitPrice, Amount = x.Amount, Remark = x.Remark }).ToList(),
            History = historyRows.Select(x => new ElectronicPaymentRequestHistoryItemViewModel
            {
                Id = x.Id, OldStatus = x.OldStatus, NewStatus = x.NewStatus, Action = x.Action, StepName = x.StepName, ChangedAt = x.ChangedAt, Remark = x.Remark,
                ChangedByName = !string.IsNullOrWhiteSpace(x.ChangedByName) ? x.ChangedByName : (!string.IsNullOrWhiteSpace(x.ChangedById) && userNames.TryGetValue(x.ChangedById, out var name) ? name : x.ChangedById)
            }).ToList()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Report(int id, bool autoPrint = false, CancellationToken cancellationToken = default)
    {
        var entity = await _db.ElectronicPaymentRequests.AsNoTracking().Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entity == null) return NotFound();

        if (string.Equals(entity.Status, ElectronicPaymentRequestStatusCodes.Paid, StringComparison.OrdinalIgnoreCase))
        {
            var signedFile = await _db.FileMasters.AsNoTracking()
                .Where(x => x.IsActive && x.DeletedAt == null
                    && x.ModuleCode == "ELECTRONIC_FORMS"
                    && x.ReferenceType == PaymentReferenceType
                    && x.ReferenceId == entity.Id.ToString()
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

        ViewData["AutoPrint"] = autoPrint;
        return View(new PaymentRequestReportViewModel
        {
            RequestNo = entity.RequestNo,
            RequestDate = entity.RequestDate,
            DepartmentProjectText = entity.DepartmentProjectCode,
            PaymentTarget = entity.PaymentTarget,
            VendorName = entity.PaymentTarget,
            CurrencyCode = entity.CurrencyCode,
            Amount = entity.Amount,
            Status = entity.Status,
            StatusDisplayName = ElectronicPaymentRequestStatusCodes.Display(entity.Status),
            PaidAt = entity.PaidAt,
            Remark = entity.Remark,
            Items = entity.Items.OrderBy(x => x.LineNo).Select(x => new PaymentRequestReportItemViewModel
            {
                LineNo = x.LineNo, Description = x.Description, Spec = x.Spec, Unit = x.Unit,
                Quantity = x.Quantity, UnitPrice = x.UnitPrice, Amount = x.Amount, Remark = x.Remark
            }).ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(int id, CancellationToken cancellationToken = default)
        => await ChangeStatus(id, new[] { ElectronicPaymentRequestStatusCodes.Draft }, ElectronicPaymentRequestStatusCodes.PendingApproval, "Submit", "請款", "已送紙本簽核。", cancellationToken);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendToFinance(int id, CancellationToken cancellationToken = default)
        => await ChangeStatus(id, new[] { ElectronicPaymentRequestStatusCodes.PendingApproval }, ElectronicPaymentRequestStatusCodes.SentToFinance, "SendToFinance", "請款", "簽核完成，已送財務。", cancellationToken);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(int id, string? reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["ErrorMessage"] = "請輸入退回原因。";
            return RedirectToAction(nameof(Details), new { id });
        }
        return await ChangeStatus(id,
            new[] { ElectronicPaymentRequestStatusCodes.PendingApproval, ElectronicPaymentRequestStatusCodes.SentToFinance },
            ElectronicPaymentRequestStatusCodes.Draft, "Return", "退回", $"退回請款單：{reason.Trim()}", cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["ErrorMessage"] = "請輸入取消原因。";
            return RedirectToAction(nameof(Details), new { id });
        }
        return await ChangeStatus(id,
            new[] { ElectronicPaymentRequestStatusCodes.Draft, ElectronicPaymentRequestStatusCodes.PendingApproval, ElectronicPaymentRequestStatusCodes.SentToFinance },
            ElectronicPaymentRequestStatusCodes.Cancelled, "Cancel", "取消", $"取消請款單：{reason.Trim()}", cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "FINANCE,SYSTEM_ADMINISTRATOR")]
    public async Task<IActionResult> Void(int id, string? reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["ErrorMessage"] = "請輸入作廢原因。";
            return RedirectToAction(nameof(Details), new { id });
        }

        return await ChangeStatus(id,
            new[] { ElectronicPaymentRequestStatusCodes.SentToFinance },
            ElectronicPaymentRequestStatusCodes.Voided, "Void", "作廢", $"作廢請款單：{reason.Trim()}", cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "FINANCE,SYSTEM_ADMINISTRATOR")]
    public async Task<IActionResult> MarkPaid(int id, DateTime? paidDate, IFormFile? signedPaymentFile, CancellationToken cancellationToken = default)
    {
        var entity = await _db.ElectronicPaymentRequests.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entity == null) return NotFound();
        if (!string.Equals(entity.Status, ElectronicPaymentRequestStatusCodes.SentToFinance, StringComparison.OrdinalIgnoreCase))
        {
            TempData["ErrorMessage"] = "只有已完成簽核並送財務的請款單，才能確認財務已付款。";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (!paidDate.HasValue)
        {
            TempData["ErrorMessage"] = "請填寫實際付款日期。";
            return RedirectToAction(nameof(Details), new { id });
        }
        var normalizedPaidDate = paidDate.Value.Date;

        string? uploadedObjectName = null;
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (signedPaymentFile is { Length: > 0 })
        {
            var extension = Path.GetExtension(signedPaymentFile.FileName);
            if (!AllowedSignedPaymentExtensions.Contains(extension))
            {
                TempData["ErrorMessage"] = "已簽核影本僅支援 PDF。";
                return RedirectToAction(nameof(Details), new { id });
            }
            if (!string.Equals(signedPaymentFile.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "已簽核影本僅支援 PDF 格式。";
                return RedirectToAction(nameof(Details), new { id });
            }
            if (signedPaymentFile.Length > MaxSignedPaymentFileSizeBytes)
            {
                TempData["ErrorMessage"] = "已簽核影本檔案不可超過 20 MB。";
                return RedirectToAction(nameof(Details), new { id });
            }

            await using var stream = signedPaymentFile.OpenReadStream();
            var pdfHeader = new byte[5];
            var headerRead = await stream.ReadAsync(pdfHeader.AsMemory(0, 5), cancellationToken);
            if (headerRead < 5 || System.Text.Encoding.ASCII.GetString(pdfHeader) != "%PDF-")
            {
                TempData["ErrorMessage"] = "檔案內容不是有效的 PDF。";
                return RedirectToAction(nameof(Details), new { id });
            }
            stream.Position = 0;
            var uploaded = await _fileStorage.UploadAsync(new FileUploadRequestDto
            {
                Content = stream,
                OriginalFileName = signedPaymentFile.FileName,
                DisplayName = $"{entity.RequestNo}_已簽核影本{extension.ToLowerInvariant()}",
                ContentType = signedPaymentFile.ContentType,
                FileSizeBytes = signedPaymentFile.Length,
                Prefix = "electronic-forms/payment-requests/signed/",
                ModuleCode = "ELECTRONIC_FORMS",
                ReferenceType = PaymentReferenceType,
                ReferenceId = entity.Id.ToString(),
                FileCategory = SignedPaymentFileCategory,
                Description = $"一般請款單 {entity.RequestNo} 財務付款時上傳之已簽核影本",
                AccessScope = "INTERNAL",
                IsPublic = false,
                IsDownloadable = true,
                UserId = userId
            }, cancellationToken);
            uploadedObjectName = uploaded.ObjectName;
        }

        try
        {
            var oldStatus = entity.Status;
            var now = DateTime.UtcNow;
            entity.Status = ElectronicPaymentRequestStatusCodes.Paid;
            entity.PaidAt = normalizedPaidDate;
            entity.UpdatedById = userId;
            entity.UpdatedAt = now;
            _db.StatusLogs.Add(new StatusLog
            {
                DocType = PaymentReferenceType,
                DocId = entity.Id,
                OldStatus = oldStatus,
                NewStatus = ElectronicPaymentRequestStatusCodes.Paid,
                Action = "MarkPaid",
                StepName = "付款",
                ChangedById = userId,
                ChangedAt = now,
                Remark = uploadedObjectName == null
                    ? $"請款單 {entity.RequestNo} 財務已確認付款完成（付款日期：{normalizedPaidDate:yyyy/MM/dd}）；未上傳已簽核影本，列印時使用系統請款單並加註已付款浮水印。"
                    : $"請款單 {entity.RequestNo} 財務已確認付款完成（付款日期：{normalizedPaidDate:yyyy/MM/dd}）；已上傳已簽核影本。"
            });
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
            ? "財務已確認付款完成；未上傳影本，列印將使用已付款浮水印版。"
            : "財務已確認付款完成；已簽核影本已保存，後續列印將直接下載該檔案。";
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<IActionResult> ChangeStatus(int id, IReadOnlyCollection<string> expected, string next, string action, string stepName, string message, CancellationToken cancellationToken)
    {
        var entity = await _db.ElectronicPaymentRequests.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entity == null) return NotFound();
        if (!expected.Any(x => string.Equals(entity.Status, x, StringComparison.OrdinalIgnoreCase)))
        {
            TempData["ErrorMessage"] = "目前狀態不允許執行此操作。";
            return RedirectToAction(nameof(Details), new { id });
        }
        var oldStatus = entity.Status;
        var now = DateTime.UtcNow;
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        entity.Status = next;
        entity.UpdatedById = userId;
        entity.UpdatedAt = now;
        _db.StatusLogs.Add(new StatusLog
        {
            DocType = PaymentReferenceType, DocId = entity.Id, OldStatus = oldStatus, NewStatus = next,
            Action = action, StepName = stepName, ChangedById = userId, ChangedAt = now, Remark = $"請款單 {entity.RequestNo} {message}"
        });
        await _db.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = message;
        return RedirectToAction(nameof(Details), new { id });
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

}
