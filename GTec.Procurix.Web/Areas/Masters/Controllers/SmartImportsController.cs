using System.Globalization;
using System.Security.Claims;
using System.Text.RegularExpressions;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Procurix.Web.Areas.Masters.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.Masters.Controllers;

[Area("Masters")]
[Route("Masters/SmartImports/[action]")]
[Authorize(Policy = "Project.Contracts.Create")]
public sealed class SmartImportsController : Controller
{
    private readonly IProjectContractService _contractService;
    private readonly IProjectContractChangeService _changeService;
    private readonly IProjectContractValuationService _valuationService;

    public SmartImportsController(IProjectContractService contractService, IProjectContractChangeService changeService, IProjectContractValuationService valuationService)
    {
        _contractService = contractService;
        _changeService = changeService;
        _valuationService = valuationService;
    }

    [HttpGet]
    public IActionResult Index() => View(new SmartImportViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Parse(SmartImportViewModel model, CancellationToken cancellationToken)
    {
        ModelState.Clear();
        if (string.IsNullOrWhiteSpace(model.SourceText))
        {
            ModelState.AddModelError(nameof(model.SourceText), "請貼上要解析的資料。");
            return View("Index", model);
        }

        ParseSource(model);
        await ResolveReferencesAsync(model, cancellationToken);
        ValidateParsed(model);
        model.IsParsed = true;
        return View("Index", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(SmartImportViewModel model, CancellationToken cancellationToken)
    {
        model.IsParsed = true;
        await ResolveReferencesAsync(model, cancellationToken);
        ValidateParsed(model);
        if (!ModelState.IsValid) return View("Index", model);

        try
        {
            var employeeId = GetCurrentEmployeeId();
            switch (model.ImportType)
            {
                case "OWNER":
                case "SUBCONTRACT":
                    var contractId = await _contractService.CreateAsync(new ProjectContractEditDto
                    {
                        ProjectId = model.ProjectId!.Value,
                        ContractTypeCode = model.ImportType,
                        ContractNo = model.ContractNo!.Trim(),
                        ContractName = model.ContractName!.Trim(),
                        OwnerVendorId = model.ImportType == "OWNER" ? model.VendorId : null,
                        ContractVendorId = model.ImportType == "SUBCONTRACT" ? model.VendorId : null,
                        VendorId = model.VendorId,
                        CurrencyId = await ResolveCurrencyIdAsync(model.CurrencyCode, cancellationToken),
                        OriginalAmount = model.OriginalAmount,
                        TaxAmount = model.TaxAmount,
                        TotalAmount = model.TotalAmount,
                        ContractAmount = model.OriginalAmount,
                        FinalContractAmount = model.OriginalAmount,
                        SignedDate = model.SignedDate,
                        ContractStartDate = model.ContractStartDate,
                        ContractEndDate = model.ContractEndDate,
                        ContractStatusCode = "DRAFT",
                        PaymentTermText = model.PaymentTermText,
                        ProgressPaymentText = model.ProgressPaymentText,
                        WarrantyText = model.WarrantyText,
                        Remark = model.Remark,
                        IsActive = true
                    }, employeeId, cancellationToken);
                    TempData["MasterSuccess"] = "資料匯入完成，已建立合約草稿。";
                    return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = contractId });

                case "CONTRACT_CHANGE":
                    var changeId = await _changeService.CreateAsync(new ProjectContractChangeEditDto
                    {
                        ProjectContractId = model.ProjectContractId!.Value,
                        ChangeNo = model.ChangeNo!.Trim(),
                        ChangeTypeCode = NormalizeChangeType(model.ChangeTypeCode),
                        ChangeDate = model.ChangeDate,
                        ChangeAmount = Math.Abs(model.ChangeAmount!.Value),
                        Description = model.ChangeDescription,
                        IsActive = true
                    }, employeeId, cancellationToken);
                    TempData["ProjectSuccess"] = "資料匯入完成，已建立合約變更單。";
                    return RedirectToAction("Details", "ProjectContractChanges", new { area = "Project", id = changeId });

                case "VALUATION":
                    var valuationId = await _valuationService.CreateAsync(new ProjectContractValuationEditDto
                    {
                        ProjectContractId = model.ProjectContractId!.Value,
                        ValuationNo = model.ValuationNo!.Trim(),
                        ValuationName = model.ValuationName!.Trim(),
                        ValuationDate = model.ValuationDate,
                        ValuationPeriodNo = model.ValuationPeriodNo,
                        ValuationPeriodStartDate = model.ValuationPeriodStartDate,
                        ValuationPeriodEndDate = model.ValuationPeriodEndDate,
                        WorkCompletedDate = model.WorkCompletedDate,
                        TaxRate = 5m,
                        ValuationAmountExcludingTax = model.ValuationAmountExcludingTax,
                        ValuationTaxAmount = model.ValuationTaxAmount,
                        ValuationAmount = model.ValuationAmountExcludingTax!.Value + (model.ValuationTaxAmount ?? 0m),
                        DeductionAmount = model.DeductionAmount,
                        RetentionAmount = model.RetentionAmount,
                        PayableAmount = model.PayableAmount,
                        ValuationStatusCode = "DRAFT",
                        Description = model.ValuationDescription,
                        IsActive = true
                    }, employeeId, cancellationToken);
                    TempData["ProjectSuccess"] = "資料匯入完成，已建立工程估驗單草稿。";
                    return RedirectToAction("Details", "ProjectContractValuations", new { area = "Project", id = valuationId });
            }
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("Index", model);
        }

        ModelState.AddModelError(nameof(model.ImportType), "不支援的匯入類型。");
        return View("Index", model);
    }

    private async Task ResolveReferencesAsync(SmartImportViewModel model, CancellationToken ct)
    {
        if (!model.ProjectId.HasValue && !string.IsNullOrWhiteSpace(model.ProjectNo))
        {
            var projects = await _contractService.SearchProjectLookupOptionsAsync(model.ProjectNo, 20, ct);
            var exact = projects.FirstOrDefault(x => string.Equals(x.Code, model.ProjectNo, StringComparison.OrdinalIgnoreCase));
            if (exact != null) { model.ProjectId = checked((int)exact.Id); model.ProjectName ??= exact.Name; }
        }

        if (!model.VendorId.HasValue && !string.IsNullOrWhiteSpace(model.VendorName))
        {
            var vendors = await _contractService.SearchVendorLookupOptionsAsync(model.VendorName, 20, ct);
            var exact = vendors.FirstOrDefault(x => string.Equals(x.Name?.Trim(), model.VendorName.Trim(), StringComparison.OrdinalIgnoreCase));
            if (exact != null) model.VendorId = checked((int)exact.Id);
        }

        if (!model.ProjectContractId.HasValue && !string.IsNullOrWhiteSpace(model.ParentContractNo))
        {
            if (model.ProjectId.HasValue)
            {
                var contracts = await _contractService.GetListByProjectIdAsync(model.ProjectId.Value, ct);
                var exact = contracts.FirstOrDefault(x => string.Equals(x.ContractNo, model.ParentContractNo, StringComparison.OrdinalIgnoreCase));
                if (exact != null) model.ProjectContractId = exact.Id;
            }
        }
    }

    private void ValidateParsed(SmartImportViewModel m)
    {
        if (m.ImportType is "OWNER" or "SUBCONTRACT")
        {
            Required(m.ProjectId, nameof(m.ProjectId), "找不到專案，請確認專案編號或手動補正。");
            Required(m.ContractNo, nameof(m.ContractNo), "請補上合約編號。");
            Required(m.ContractName, nameof(m.ContractName), "請補上合約名稱。");
            Required(m.VendorId, nameof(m.VendorId), m.ImportType == "OWNER" ? "找不到業主／客戶，請確認名稱。" : "找不到下包廠商，請確認名稱。");
            if (!m.OriginalAmount.HasValue && !m.TotalAmount.HasValue) ModelState.AddModelError(nameof(m.OriginalAmount), "未稅金額或含稅總額至少需提供一項。");
            if (m.ContractStartDate.HasValue && m.ContractEndDate.HasValue && m.ContractStartDate > m.ContractEndDate) ModelState.AddModelError(nameof(m.ContractEndDate), "合約結束日不得早於開始日。");
            if (m.OriginalAmount.HasValue && m.TaxAmount.HasValue && m.TotalAmount.HasValue && Math.Abs(m.OriginalAmount.Value + m.TaxAmount.Value - m.TotalAmount.Value) > 1m)
                ModelState.AddModelError(nameof(m.TotalAmount), "未稅金額加稅額與含稅總額不一致。");
        }
        else if (m.ImportType == "CONTRACT_CHANGE")
        {
            Required(m.ProjectContractId, nameof(m.ProjectContractId), "找不到所屬合約，請提供專案編號與合約編號。");
            Required(m.ChangeNo, nameof(m.ChangeNo), "請補上變更編號。");
            Required(m.ChangeDate, nameof(m.ChangeDate), "請補上變更日期。");
            Required(m.ChangeAmount, nameof(m.ChangeAmount), "請補上變更金額。");
        }
        else if (m.ImportType == "VALUATION")
        {
            Required(m.ProjectContractId, nameof(m.ProjectContractId), "找不到所屬下包合約，請提供專案編號與合約編號。");
            Required(m.ValuationNo, nameof(m.ValuationNo), "請補上估驗編號。");
            Required(m.ValuationName, nameof(m.ValuationName), "請補上估驗名稱。");
            Required(m.ValuationPeriodStartDate, nameof(m.ValuationPeriodStartDate), "請補上估驗期間起日。");
            Required(m.ValuationPeriodEndDate, nameof(m.ValuationPeriodEndDate), "請補上估驗期間迄日。");
            Required(m.WorkCompletedDate, nameof(m.WorkCompletedDate), "請補上本次估驗完成日期。");
            Required(m.ValuationAmountExcludingTax, nameof(m.ValuationAmountExcludingTax), "請補上本期估驗未稅金額。");
            if (m.ValuationPeriodStartDate.HasValue && m.ValuationPeriodEndDate.HasValue && m.ValuationPeriodStartDate > m.ValuationPeriodEndDate)
                ModelState.AddModelError(nameof(m.ValuationPeriodEndDate), "估驗期間迄日不得早於起日。");
        }
    }

    private void Required<T>(T? value, string key, string message) where T : struct
    {
        if (!value.HasValue) ModelState.AddModelError(key, message);
    }

    private void Required(string? value, string key, string message)
    {
        if (string.IsNullOrWhiteSpace(value)) ModelState.AddModelError(key, message);
    }

    private void ParseSource(SmartImportViewModel m)
    {
        m.Warnings.Clear(); m.UnmappedLines.Clear();
        foreach (var raw in Regex.Split(m.SourceText ?? string.Empty, "\\r?\\n").Select(x => x.Trim()).Where(x => x.Length > 0))
        {
            var match = Regex.Match(raw, @"^(?<label>.+?)[：:=＝\t]\s*(?<value>.+)$");
            if (!match.Success) { m.UnmappedLines.Add(raw); continue; }
            var label = Normalize(match.Groups["label"].Value);
            var value = match.Groups["value"].Value.Trim();
            if (!Assign(m, label, value)) m.UnmappedLines.Add(raw);
        }
        if (m.UnmappedLines.Count > 0) m.Warnings.Add($"有 {m.UnmappedLines.Count} 行尚未對應欄位，請確認是否需要補入備註。");
        if (m.OriginalAmount.HasValue && !m.TaxAmount.HasValue && m.TotalAmount.HasValue) m.TaxAmount = m.TotalAmount - m.OriginalAmount;
        if (m.OriginalAmount.HasValue && m.TaxAmount.HasValue && !m.TotalAmount.HasValue) m.TotalAmount = m.OriginalAmount + m.TaxAmount;
        if (m.ValuationAmountExcludingTax.HasValue && !m.ValuationTaxAmount.HasValue) m.ValuationTaxAmount = Math.Round(m.ValuationAmountExcludingTax.Value * 0.05m, 0, MidpointRounding.AwayFromZero);
        if (m.ValuationAmountExcludingTax.HasValue && !m.PayableAmount.HasValue) m.PayableAmount = m.ValuationAmountExcludingTax + (m.ValuationTaxAmount ?? 0m) - (m.DeductionAmount ?? 0m) - (m.RetentionAmount ?? 0m);
    }

    private static bool Assign(SmartImportViewModel m, string label, string value)
    {
        if (Has(label,"專案編號","工程編號","案號")) m.ProjectNo=value;
        else if (Has(label,"專案名稱","工程名稱")) m.ProjectName=value;
        else if (Has(label,"廠商","廠商名稱","承攬廠商","下包廠商","業主","客戶","甲方","乙方")) m.VendorName=value;
        else if (Has(label,"統一編號","統編")) m.TaxIdNumber=value;
        else if (Has(label,"所屬合約編號","母合約編號","原合約編號")) m.ParentContractNo=value;
        else if (Has(label,"合約編號","契約編號")) { if (m.ImportType is "CONTRACT_CHANGE" or "VALUATION") m.ParentContractNo=value; else m.ContractNo=value; }
        else if (Has(label,"合約名稱","契約名稱")) m.ContractName=value;
        else if (Has(label,"幣別","幣別代碼")) m.CurrencyCode=value;
        else if (Has(label,"未稅金額","合約金額未稅","原始合約金額","契約金額未稅")) m.OriginalAmount=Money(value);
        else if (Has(label,"稅額","營業稅")) m.TaxAmount=Money(value);
        else if (Has(label,"含稅總額","合約總額","合約金額含稅","契約總額")) m.TotalAmount=Money(value);
        else if (Has(label,"簽約日期","訂約日期")) m.SignedDate=Date(value);
        else if (Has(label,"合約開始日","契約開始日","開工日期")) m.ContractStartDate=Date(value);
        else if (Has(label,"合約結束日","契約結束日","完工日期")) m.ContractEndDate=Date(value);
        else if (Has(label,"付款條件","付款方式")) m.PaymentTermText=value;
        else if (Has(label,"進度款","估驗條件","請款條件")) m.ProgressPaymentText=value;
        else if (Has(label,"保固","保固條件","保固期間")) m.WarrantyText=value;
        else if (Has(label,"備註","說明")) m.Remark=value;
        else if (Has(label,"變更編號","追加減編號")) m.ChangeNo=value;
        else if (Has(label,"變更類型","追加減類型")) m.ChangeTypeCode=value;
        else if (Has(label,"變更日期","追加減日期")) m.ChangeDate=Date(value);
        else if (Has(label,"變更金額","追加減金額")) m.ChangeAmount=Money(value);
        else if (Has(label,"變更說明","追加減說明")) m.ChangeDescription=value;
        else if (Has(label,"估驗編號","計價編號")) m.ValuationNo=value;
        else if (Has(label,"估驗名稱","計價名稱")) m.ValuationName=value;
        else if (Has(label,"估驗日期","計價日期")) m.ValuationDate=Date(value);
        else if (Has(label,"估驗期別","估驗期次","期別")) m.ValuationPeriodNo=Int(value);
        else if (Has(label,"估驗期間起日","估驗起日")) m.ValuationPeriodStartDate=Date(value);
        else if (Has(label,"估驗期間迄日","估驗迄日")) m.ValuationPeriodEndDate=Date(value);
        else if (Has(label,"本次完成日期","本次估驗完成日期")) m.WorkCompletedDate=Date(value);
        else if (Has(label,"本期估驗未稅金額","估驗未稅金額","本期未稅金額")) m.ValuationAmountExcludingTax=Money(value);
        else if (Has(label,"本期估驗稅額","估驗稅額")) m.ValuationTaxAmount=Money(value);
        else if (Has(label,"扣款金額","代扣款")) m.DeductionAmount=Money(value);
        else if (Has(label,"保留款")) m.RetentionAmount=Money(value);
        else if (Has(label,"應付金額","實付金額")) m.PayableAmount=Money(value);
        else if (Has(label,"估驗說明","計價說明")) m.ValuationDescription=value;
        else return false;
        return true;
    }

    private async Task<int?> ResolveCurrencyIdAsync(string? code, CancellationToken ct)
    {
        var options = await _contractService.GetCurrencyOptionsAsync(ct);
        var id = options.FirstOrDefault(x => string.Equals(x.Code, string.IsNullOrWhiteSpace(code) ? "TWD" : code.Trim(), StringComparison.OrdinalIgnoreCase))?.Id;
        return id.HasValue ? checked((int)id.Value) : null;
    }

    private static string NormalizeChangeType(string? text) => text?.Contains("減") == true || text?.Equals("DEDUCT", StringComparison.OrdinalIgnoreCase) == true ? "DEDUCT" : "ADD";
    private static bool Has(string label, params string[] aliases) => aliases.Any(x => Normalize(x) == label);
    private static string Normalize(string value) => Regex.Replace(value ?? string.Empty, @"[\s（）()\[\]【】_/\-]", string.Empty).Trim().ToUpperInvariant();
    private static int? Int(string value) => int.TryParse(Regex.Match(value, @"\d+").Value, out var n) ? n : null;
    private static decimal? Money(string value)
    {
        var t=value.Replace(",","").Replace("NT$","",StringComparison.OrdinalIgnoreCase).Replace("TWD","",StringComparison.OrdinalIgnoreCase).Replace("新台幣","").Replace("元","").Trim();
        decimal multiple=1;
        if(t.EndsWith("萬")){multiple=10000;t=t[..^1];} else if(t.EndsWith("億")){multiple=100000000;t=t[..^1];}
        return decimal.TryParse(Regex.Match(t,@"-?\d+(\.\d+)?").Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var n)?n*multiple:null;
    }
    private static DateTime? Date(string value)
    {
        var t=value.Trim();
        var roc=Regex.Match(t,@"(?:民國)?(?<y>\d{2,3})[年/.-](?<m>\d{1,2})[月/.-](?<d>\d{1,2})日?");
        if(roc.Success && int.Parse(roc.Groups["y"].Value)<1911) return new DateTime(int.Parse(roc.Groups["y"].Value)+1911,int.Parse(roc.Groups["m"].Value),int.Parse(roc.Groups["d"].Value));
        return DateTime.TryParse(t,CultureInfo.GetCultureInfo("zh-TW"),DateTimeStyles.AllowWhiteSpaces,out var d)?d:null;
    }
    private int? GetCurrentEmployeeId(){var raw=User.FindFirst("EmployeeID")?.Value??User.FindFirst("EmployeeId")?.Value??User.FindFirst(ClaimTypes.NameIdentifier)?.Value;return int.TryParse(raw,out var id)?id:null;}
}
