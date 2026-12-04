using System.Security.Claims;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

using GTec.Domain.Authorization;
using GTec.Procurix.Web.Authorization;
namespace GTec.Procurix.Web.Areas.Project.Controllers
{
    [Area("Project")]
    [Authorize]
    [Route("Project/[controller]/[action]")]
    public class ProjectContractBillingsController : Controller
    {
        private const string OwnerContractTypeCode = "OWNER";
        private readonly IProjectContractService _projectContractService;
        private readonly IProjectContractBillingService _projectContractBillingService;
        private readonly IProjectBusinessAttachmentService _projectBusinessAttachmentService;

        public ProjectContractBillingsController(
            IProjectContractService projectContractService,
            IProjectContractBillingService projectContractBillingService,
            IProjectBusinessAttachmentService projectBusinessAttachmentService)
        {
            _projectContractService = projectContractService;
            _projectContractBillingService = projectContractBillingService;
            _projectBusinessAttachmentService = projectBusinessAttachmentService;
        }

        [ProjectPermission(ProjectPermissionCodes.ViewBillingPayments, ProjectResourceType.ProjectContract, "projectContractId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "projectContractId")]
        [HttpGet]
        public async Task<IActionResult> Index(int projectContractId, CancellationToken cancellationToken)
        {
            var contract = await _projectContractService.GetByIdAsync(projectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!IsOwnerContract(contract.ContractTypeCode))
            {
                TempData["ProjectError"] = "只有上包合約可以查看上包請款 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = projectContractId });
            }

            var model = await _projectContractBillingService.GetListByContractIdAsync(projectContractId, cancellationToken);
            ViewBag.Contract = contract;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ViewBillingPayments, ProjectResourceType.ProjectContractBilling, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractBilling, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var model = await _projectContractBillingService.GetByIdAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的上包請款 / 計價資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!IsOwnerContract(model.ContractTypeCode))
            {
                TempData["ProjectError"] = "只有上包合約可以查看上包請款 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }

            ViewBag.Attachments = await _projectBusinessAttachmentService.GetListAsync("PROJECT_CONTRACT_BILLING", model.Id, cancellationToken);
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractBillings, ProjectResourceType.ProjectContract, "projectContractId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "projectContractId")]
        [HttpGet]
        public async Task<IActionResult> Create(int projectContractId, CancellationToken cancellationToken)
        {
            var contract = await _projectContractService.GetByIdAsync(projectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!IsOwnerContract(contract.ContractTypeCode))
            {
                TempData["ProjectError"] = "只有上包合約可以新增上包請款 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = projectContractId });
            }

            var model = await _projectContractBillingService.GetForCreateAsync(projectContractId, cancellationToken);
            await PopulateLookupViewDataAsync(model, cancellationToken);
            ViewBag.Contract = contract;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractBillings, ProjectResourceType.ProjectContract, "model", PropertyName = nameof(ProjectContractBillingEditDto.ProjectContractId))]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "model", PropertyName = nameof(ProjectContractBillingEditDto.ProjectContractId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProjectContractBillingEditDto model, CancellationToken cancellationToken)
        {
            var contract = await _projectContractService.GetByIdAsync(model.ProjectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!IsOwnerContract(contract.ContractTypeCode))
            {
                TempData["ProjectError"] = "只有上包合約可以新增上包請款 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }

            try
            {
                await _projectContractBillingService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "上包請款 / 計價新增成功，合約累計工程款與計價執行率已重新計算。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractBillings, ProjectResourceType.ProjectContractBilling, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractBilling, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectContractBillingService.GetForEditAsync(id, cancellationToken);
                var contract = await _projectContractService.GetByIdAsync(model.ProjectContractId, cancellationToken);
                if (contract == null)
                {
                    TempData["ProjectError"] = "找不到指定的合約資料。";
                    return RedirectToAction("Index", "Projects", new { area = "Project" });
                }

                if (!IsOwnerContract(contract.ContractTypeCode))
                {
                    TempData["ProjectError"] = "只有上包合約可以編輯上包請款 / 計價紀錄。";
                    return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
                }

                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractBillings, ProjectResourceType.ProjectContractBilling, "id", ComparisonResourceType = ProjectResourceType.ProjectContract, ComparisonArgumentName = "model", ComparisonPropertyName = nameof(ProjectContractBillingEditDto.ProjectContractId))]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractBilling, "id")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProjectContractBillingEditDto model, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            var contract = await _projectContractService.GetByIdAsync(model.ProjectContractId, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!IsOwnerContract(contract.ContractTypeCode))
            {
                TempData["ProjectError"] = "只有上包合約可以編輯上包請款 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }

            try
            {
                await _projectContractBillingService.UpdateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "上包請款 / 計價更新成功，合約累計工程款與計價執行率已重新計算。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.Contract = contract;
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractBillings, ProjectResourceType.ProjectContractBilling, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractBilling, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var model = await _projectContractBillingService.GetByIdAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的上包請款 / 計價資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            if (!IsOwnerContract(model.ContractTypeCode))
            {
                TempData["ProjectError"] = "只有上包合約可以刪除上包請款 / 計價紀錄。";
                return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = model.ProjectContractId });
            }

            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractBillings, ProjectResourceType.ProjectContractBilling, "id", ComparisonResourceType = ProjectResourceType.ProjectContract, ComparisonArgumentName = "projectContractId")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractBilling, "id")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, int projectContractId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectContractBillingService.DeleteAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "上包請款 / 計價已刪除，合約累計工程款與計價執行率已重新計算。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction("Details", "ProjectContracts", new { area = "Project", id = projectContractId });
        }


        [ProjectPermission(ProjectPermissionCodes.ManageContractBillings, ProjectResourceType.ProjectContractBilling, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractBilling, "id")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(200L * 1024L * 1024L)]
        public async Task<IActionResult> UploadAttachments(int id, string fileCategory, string? description, List<IFormFile>? files, CancellationToken cancellationToken)
        {
            try
            {
                if (files == null || files.Count == 0) throw new InvalidOperationException("請選擇至少一個附件。");
                var uploadItems = new List<(Stream Content, string FileName, string? ContentType, long Length)>();
                foreach (var file in files.Where(x => x.Length > 0))
                    uploadItems.Add((file.OpenReadStream(), file.FileName, file.ContentType, file.Length));
                try
                {
                    await _projectBusinessAttachmentService.UploadManyAsync("PROJECT_CONTRACT_BILLING", id, fileCategory, description, uploadItems, GetCurrentUserId(), cancellationToken);
                }
                finally
                {
                    foreach (var item in uploadItems) await item.Content.DisposeAsync();
                }
                TempData["ProjectSuccess"] = "上包請款附件已上傳。";
            }
            catch (Exception ex) { this.SetErrorMessage(ex); }
            return RedirectToAction(nameof(Details), new { id });
        }

        [ProjectPermission(ProjectPermissionCodes.ViewBillingPayments, ProjectResourceType.ProjectContractBilling, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractBilling, "id")]
        [HttpGet]
        public async Task<IActionResult> DownloadAttachment(int id, int fileMasterId, CancellationToken cancellationToken)
        {
            try
            {
                var result = await _projectBusinessAttachmentService.DownloadAsync("PROJECT_CONTRACT_BILLING", id, fileMasterId, GetCurrentUserId(), HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString(), cancellationToken);
                return File(result.Content.ToArray(), result.ContentType, result.FileName);
            }
            catch (Exception ex) { this.SetErrorMessage(ex); return RedirectToAction(nameof(Details), new { id }); }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContractBillings, ProjectResourceType.ProjectContractBilling, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContractBilling, "id")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAttachment(int id, int fileMasterId, CancellationToken cancellationToken)
        {
            try
            {
                await _projectBusinessAttachmentService.DeleteAsync("PROJECT_CONTRACT_BILLING", id, fileMasterId, GetCurrentUserId(), cancellationToken);
                TempData["ProjectSuccess"] = "附件已刪除。";
            }
            catch (Exception ex) { this.SetErrorMessage(ex); }
            return RedirectToAction(nameof(Details), new { id });
        }

        private async Task PopulateLookupViewDataAsync(ProjectContractBillingEditDto model, CancellationToken cancellationToken)
        {
            ViewBag.BillingStatusOptions = ToCodeSelectList(
                await _projectContractBillingService.GetBillingStatusOptionsAsync(cancellationToken),
                model.BillingStatusCode,
                true);
        }

        private static List<SelectListItem> ToCodeSelectList(IReadOnlyList<LookupOptionDto> items, string? selectedValue, bool includeEmpty = false)
        {
            var result = new List<SelectListItem>();
            if (includeEmpty)
            {
                result.Add(new SelectListItem { Value = string.Empty, Text = "請選擇" });
            }

            result.AddRange(items.Select(x => new SelectListItem
            {
                Value = x.Code,
                Text = string.IsNullOrWhiteSpace(x.Code) ? x.Name : $"{x.Name}（{x.Code}）",
                Selected = !string.IsNullOrWhiteSpace(selectedValue) && x.Code == selectedValue
            }));

            return result;
        }

        private static bool IsOwnerContract(string? contractTypeCode)
        {
            return string.Equals(contractTypeCode, OwnerContractTypeCode, StringComparison.OrdinalIgnoreCase);
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }

        private int? GetCurrentEmployeeId()
        {
            var raw = User.FindFirst("EmployeeID")?.Value
                      ?? User.FindFirst("EmployeeId")?.Value
                      ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return int.TryParse(raw, out var employeeId) ? employeeId : null;
        }
    }
}
