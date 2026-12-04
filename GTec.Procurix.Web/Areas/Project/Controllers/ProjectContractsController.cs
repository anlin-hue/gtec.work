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
    public class ProjectContractsController : Controller
    {
        private readonly IProjectContractService _projectContractService;
        private readonly IProjectContractChangeService _projectContractChangeService;
        private readonly IProjectContractBillingService _projectContractBillingService;
        private readonly IProjectContractValuationService _projectContractValuationService;
        private readonly IProjectContractFileService _projectContractFileService;
        private readonly IProjectBusinessAttachmentService _projectBusinessAttachmentService;
        private readonly IProjectService _projectService;
        private readonly IProjectPagePermissionService _projectPagePermissionService;
        private readonly IAuthorizationService _authorizationService;
        private readonly IProjectDataScopeService _projectDataScopeService;

        public ProjectContractsController(
            IProjectContractService projectContractService,
            IProjectContractChangeService projectContractChangeService,
            IProjectContractBillingService projectContractBillingService,
            IProjectContractValuationService projectContractValuationService,
            IProjectContractFileService projectContractFileService,
            IProjectBusinessAttachmentService projectBusinessAttachmentService,
            IProjectService projectService,
            IProjectPagePermissionService projectPagePermissionService,
            IAuthorizationService authorizationService,
            IProjectDataScopeService projectDataScopeService)
        {
            _projectContractService = projectContractService;
            _projectContractChangeService = projectContractChangeService;
            _projectContractBillingService = projectContractBillingService;
            _projectContractValuationService = projectContractValuationService;
            _projectContractFileService = projectContractFileService;
            _projectBusinessAttachmentService = projectBusinessAttachmentService;
            _projectService = projectService;
            _projectPagePermissionService = projectPagePermissionService;
            _authorizationService = authorizationService;
            _projectDataScopeService = projectDataScopeService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(ProjectContractListFilterDto filter, CancellationToken cancellationToken)
        {
            ProjectDto? project = null;
            ProjectPagePermissions? scopedPermissions = null;
            var dataAccess = await _projectDataScopeService.BuildContractAccessAsync(
                User,
                filter.ProjectId,
                cancellationToken);

            if (!dataAccess.HasAnyAccess)
            {
                return Forbid();
            }

            if (filter.ProjectId.HasValue)
            {
                project = await _projectService.GetByIdAsync(filter.ProjectId.Value, cancellationToken);
                if (project == null)
                {
                    TempData["ProjectError"] = "找不到指定的專案資料。";
                    return RedirectToAction("Index", "Projects", new { area = "Project" });
                }

                if (!IsFormalProjectStage(project))
                {
                    TempData["ProjectError"] = "此案件尚未轉為正式專案，備標階段不開放合約管理。";
                    return RedirectToAction("Details", "Projects", new { area = "Project", id = filter.ProjectId.Value });
                }

                scopedPermissions = await _projectPagePermissionService.GetAsync(User, filter.ProjectId.Value, cancellationToken);
            }

            var canSortContractAmounts = scopedPermissions?.CanViewContractAmounts
                ?? (await _authorizationService.AuthorizeAsync(User, ProjectPermissionCodes.ViewContractAmounts)).Succeeded;
            var canSortBillingPayments = scopedPermissions?.CanViewBillingPayments
                ?? (await _authorizationService.AuthorizeAsync(User, ProjectPermissionCodes.ViewBillingPayments)).Succeeded;
            NormalizeSensitiveSort(filter, canSortContractAmounts, canSortBillingPayments);

            var result = await _projectContractService.GetPagedListAsync(filter, dataAccess, cancellationToken);
            var permissionByProjectId = new Dictionary<int, ProjectPagePermissions>();
            foreach (var projectId in result.Items.Select(x => x.ProjectId).Distinct())
            {
                permissionByProjectId[projectId] = scopedPermissions != null && scopedPermissions.ProjectId == projectId
                    ? scopedPermissions
                    : await _projectPagePermissionService.GetAsync(User, projectId, cancellationToken);
            }

            foreach (var item in result.Items)
            {
                if (permissionByProjectId.TryGetValue(item.ProjectId, out var permissions))
                {
                    ApplyContractFinancialAccess(item, permissions);
                }
            }

            await PopulateIndexLookupViewDataAsync(filter, cancellationToken);
            ViewBag.Filter = filter;
            ViewBag.ProjectDetail = project;
            ViewBag.ScopeTitle = project == null ? GetScopeTitle(filter.ContractTypeCode) : "合約管理";
            ViewBag.ScopeDescription = project == null
                ? GetScopeDescription(filter.ContractTypeCode)
                : "集中維護本專案的上包、下包、採購與服務合約，並作為後續請款、估驗、變更與附件管理依據。";
            ViewBag.CreateContractTypeCode = NormalizeContractTypeCode(filter.ContractTypeCode);
            ViewBag.ProjectPermissionByProjectId = permissionByProjectId;
            ViewBag.ProjectPagePermissions = scopedPermissions;
            ViewBag.CanSortContractAmounts = canSortContractAmounts;
            ViewBag.CanSortBillingPayments = canSortBillingPayments;
            return View(result);
        }

        [ProjectPermission(ProjectPermissionCodes.ViewContracts, ProjectResourceType.ProjectContract, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var dataAccess = await _projectDataScopeService.BuildContractAccessAsync(User, cancellationToken: cancellationToken);
            var model = await _projectContractService.GetByIdAsync(id, dataAccess, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            var projectPermissions = await _projectPagePermissionService.GetAsync(User, model.ProjectId, cancellationToken);
            var contractChanges = await _projectContractChangeService.GetListByContractIdAsync(id, cancellationToken);
            if (!projectPermissions.CanViewContractAmounts)
            {
                foreach (var change in contractChanges)
                {
                    change.ChangeAmount = 0m;
                    change.SignedChangeAmount = 0m;
                    change.OriginalContractAmount = null;
                    change.NewContractAmount = null;
                }
            }

            ApplyContractFinancialAccess(model, projectPermissions);
            ViewBag.ProjectPagePermissions = projectPermissions;
            ViewBag.ContractFiles = await _projectContractFileService.GetListByContractIdAsync(id, cancellationToken);
            ViewBag.BusinessAttachments = await _projectBusinessAttachmentService.GetListAsync("PROJECT_CONTRACT", id, cancellationToken);
            ViewBag.ContractChanges = contractChanges;
            ViewBag.ContractBillings = projectPermissions.CanViewBillingPayments
                ? await _projectContractBillingService.GetListByContractIdAsync(id, cancellationToken)
                : Array.Empty<ProjectContractBillingListItemDto>();
            ViewBag.ContractValuations = projectPermissions.CanViewBillingPayments
                ? await _projectContractValuationService.GetListByContractIdAsync(id, cancellationToken)
                : Array.Empty<ProjectContractValuationListItemDto>();
            ViewBag.CanCreateNextValuation = await _projectContractValuationService.CanCreateNextAsync(id, cancellationToken);
            ViewBag.CanCancelPurchaseOrderConversion = await _projectContractService.CanCancelPurchaseOrderConversionAsync(id, cancellationToken);
            var closeContractCheck = await _projectContractService.GetCloseCheckAsync(id, cancellationToken);
            ViewBag.CloseContractCheck = closeContractCheck;
            ViewBag.CanCloseContract = closeContractCheck.AllPassed;
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContracts, ProjectResourceType.ProjectContract, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "id")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Close(int id, CancellationToken cancellationToken)
        {
            try
            {
                await _projectContractService.CloseAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "下包合約已結案。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpGet]
        public async Task<IActionResult> CreateFromPurchaseOrder(int purchaseOrderId, CancellationToken cancellationToken)
        {
            var authorized = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ConvertProcurementCaseToProjectContract)).Succeeded
                || (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ManageContracts)).Succeeded
                || User.IsInRole("SYSTEM_ADMINISTRATOR");
            if (!authorized) return Forbid();

            try
            {
                var model = await _projectContractService.GetForCreateFromPurchaseOrderAsync(purchaseOrderId, cancellationToken);
                var dataAccess = await _projectDataScopeService.BuildContractAccessAsync(User, model.ProjectId, cancellationToken);
                if (dataAccess.GetScope(model.ProjectId) == GTec.Application.Common.Authorization.ProjectDataScope.None) return Forbid();
                if (!await IsFormalProjectStageAsync(model.ProjectId, cancellationToken))
                {
                    TempData["ProjectError"] = "此案件尚未轉為正式專案，備標階段不開放新增合約。";
                    return RedirectToAction("Details", "Projects", new { area = "Project", id = model.ProjectId });
                }
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ScopeTitle = "下包合約";
                return View("Create", model);
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "PurchaseOrders", new { area = "Procurement" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateFromPurchaseOrder(ProjectContractEditDto model, CancellationToken cancellationToken)
        {
            var authorized = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ConvertProcurementCaseToProjectContract)).Succeeded
                || (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ManageContracts)).Succeeded
                || User.IsInRole("SYSTEM_ADMINISTRATOR");
            if (!authorized) return Forbid();
            if (!model.SourcePurchaseOrderId.HasValue) return BadRequest();

            // 核准採購單本身即為對供應商成立的採購契約；轉入專案合約時直接建立為「已簽約」。
            model.ContractStatusCode = "SIGNED";

            var dataAccess = await _projectDataScopeService.BuildContractAccessAsync(User, model.ProjectId, cancellationToken);
            if (dataAccess.GetScope(model.ProjectId) == GTec.Application.Common.Authorization.ProjectDataScope.None) return Forbid();

            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ScopeTitle = "下包合約";
                return View("Create", model);
            }

            try
            {
                var id = await _projectContractService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "已由核准採購單建立已簽約下包合約。";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ScopeTitle = "下包合約";
                return View("Create", model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelPurchaseOrderConversion(int id, CancellationToken cancellationToken)
        {
            var authorized = (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ConvertProcurementCaseToProjectContract)).Succeeded
                || (await _authorizationService.AuthorizeAsync(User, null, ProjectPermissionCodes.ManageContracts)).Succeeded
                || User.IsInRole("SYSTEM_ADMINISTRATOR");
            if (!authorized) return Forbid();

            var contract = await _projectContractService.GetByIdAsync(id, cancellationToken);
            if (contract == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "PurchaseOrders", new { area = "Procurement" });
            }

            if (!contract.SourcePurchaseOrderId.HasValue)
            {
                TempData["ProjectError"] = "此合約不是由採購單轉入，無法取消轉換。";
                return RedirectToAction(nameof(Details), new { id });
            }

            var dataAccess = await _projectDataScopeService.BuildContractAccessAsync(User, contract.ProjectId, cancellationToken);
            if (dataAccess.GetScope(contract.ProjectId) == GTec.Application.Common.Authorization.ProjectDataScope.None) return Forbid();

            var sourcePurchaseOrderNo = contract.SourcePurchaseOrderNo;
            try
            {
                await _projectContractService.CancelPurchaseOrderConversionAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "已取消轉下包合約，來源採購單可重新選擇一般採購流程或再次轉換。";
                return RedirectToAction("Index", "PurchaseOrders", new { area = "Procurement", keyword = sourcePurchaseOrderNo });
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContracts, ProjectResourceType.Project, "projectId", AllowGlobalPermissionWhenResourceMissing = true)]
        [HttpGet]
        public async Task<IActionResult> Create(int? projectId, string? contractTypeCode, CancellationToken cancellationToken)
        {
            if (projectId.HasValue)
            {
                var dataAccess = await _projectDataScopeService.BuildContractAccessAsync(User, projectId.Value, cancellationToken);
                if (dataAccess.GetScope(projectId.Value) == GTec.Application.Common.Authorization.ProjectDataScope.None)
                {
                    return Forbid();
                }
            }

            if (projectId.HasValue && !await IsFormalProjectStageAsync(projectId.Value, cancellationToken))
            {
                TempData["ProjectError"] = "此案件尚未轉為正式專案，備標階段不開放新增合約。";
                return RedirectToAction("Details", "Projects", new { area = "Project", id = projectId.Value });
            }

            var model = await _projectContractService.GetForCreateAsync(projectId, contractTypeCode, cancellationToken);
            await PopulateLookupViewDataAsync(model, cancellationToken);
            ViewBag.ScopeTitle = GetScopeTitle(model.ContractTypeCode);
            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContracts, ProjectResourceType.Project, "model", PropertyName = nameof(ProjectContractEditDto.ProjectId))]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.Project, "model", PropertyName = nameof(ProjectContractEditDto.ProjectId))]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProjectContractEditDto model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ScopeTitle = GetScopeTitle(model.ContractTypeCode);
                return View(model);
            }

            try
            {
                var id = await _projectContractService.CreateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "合約新增成功。";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ScopeTitle = GetScopeTitle(model.ContractTypeCode);
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContracts, ProjectResourceType.ProjectContract, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            try
            {
                var model = await _projectContractService.GetForEditAsync(id, cancellationToken);
                if (string.Equals(model.ContractStatusCode, "COMPLETED", StringComparison.OrdinalIgnoreCase))
                {
                    TempData["ProjectError"] = "此合約已結案，不可再編輯主要資料。";
                    return RedirectToAction(nameof(Details), new { id });
                }
                await PopulateLookupViewDataAsync(model, cancellationToken);
                return View(model);
            }
            catch (KeyNotFoundException ex)
            {
                this.SetErrorMessage(ex);
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContracts, ProjectResourceType.ProjectContract, "id", ComparisonResourceType = ProjectResourceType.Project, ComparisonArgumentName = "model", ComparisonPropertyName = nameof(ProjectContractEditDto.ProjectId))]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "id")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProjectContractEditDto model, CancellationToken cancellationToken)
        {
            if (!model.Id.HasValue)
            {
                model.Id = id;
            }

            if (model.Id != id)
            {
                return BadRequest();
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ScopeTitle = GetScopeTitle(model.ContractTypeCode);
                return View(model);
            }

            try
            {
                await _projectContractService.UpdateAsync(model, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "合約更新成功。";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception ex)
            {
                this.AddFormError(ex);
                await PopulateLookupViewDataAsync(model, cancellationToken);
                ViewBag.ScopeTitle = GetScopeTitle(model.ContractTypeCode);
                return View(model);
            }
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContracts, ProjectResourceType.ProjectContract, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "id")]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var model = await _projectContractService.GetByIdAsync(id, cancellationToken);
            if (model == null)
            {
                TempData["ProjectError"] = "找不到指定的合約資料。";
                return RedirectToAction("Index", "Projects", new { area = "Project" });
            }

            return View(model);
        }

        [ProjectPermission(ProjectPermissionCodes.ManageContracts, ProjectResourceType.ProjectContract, "id")]
        [ProjectDataScope(ProjectScopedDataKind.Contract, ProjectResourceType.ProjectContract, "id")]
        [HttpPost("{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
        {
            var contract = await _projectContractService.GetByIdAsync(id, cancellationToken);
            var projectId = contract?.ProjectId;

            try
            {
                await _projectContractService.DeleteAsync(id, GetCurrentEmployeeId(), cancellationToken);
                TempData["ProjectSuccess"] = "合約已刪除。";
            }
            catch (Exception ex)
            {
                this.SetErrorMessage(ex);
            }

            return projectId.HasValue
                ? RedirectToAction(nameof(Index), new { ProjectId = projectId.Value })
                : RedirectToAction("Index", "Projects", new { area = "Project" });
        }

        
        [ProjectPermission(ProjectPermissionCodes.ViewContracts, ProjectResourceType.Project, "projectId", AllowGlobalPermissionWhenResourceMissing = true)]
        [HttpGet]
        public async Task<IActionResult> ProjectLookup(int? projectId, string? keyword, CancellationToken cancellationToken)
        {
            var items = await _projectContractService.SearchProjectLookupOptionsAsync(keyword, 20, cancellationToken);
            return Json(items.Select(x => new
            {
                id = x.Id,
                code = x.Code,
                text = x.Name,
                meta = string.IsNullOrWhiteSpace(x.Code) ? "專案主檔" : "專案主檔｜編號：" + x.Code
            }));
        }

        
        [ProjectPermission(ProjectPermissionCodes.ViewContracts, ProjectResourceType.Project, "projectId", AllowGlobalPermissionWhenResourceMissing = true)]
        [HttpGet]
        public async Task<IActionResult> VendorLookup(int? projectId, string? keyword, CancellationToken cancellationToken)
        {
            var items = await _projectContractService.SearchVendorLookupOptionsAsync(keyword, 20, cancellationToken);
            return Json(items.Select(x => new
            {
                id = x.Id,
                code = x.Code,
                text = x.Name,
                meta = string.IsNullOrWhiteSpace(x.Code) ? "廠商主檔" : "廠商主檔｜代碼：" + x.Code
            }));
        }

        private async Task PopulateIndexLookupViewDataAsync(ProjectContractListFilterDto filter, CancellationToken cancellationToken)
        {
            ViewBag.ContractTypeOptions = ToCodeSelectList(
                await _projectContractService.GetContractTypeOptionsAsync(cancellationToken),
                filter.ContractTypeCode,
                true);

            ViewBag.ContractStatusOptions = ToCodeSelectList(
                await _projectContractService.GetContractStatusOptionsAsync(cancellationToken),
                filter.ContractStatusCode,
                true);

            ViewBag.SelectedProject = filter.ProjectId.HasValue
                ? await _projectContractService.GetProjectLookupOptionByIdAsync(filter.ProjectId.Value, cancellationToken)
                : null;

            ViewBag.SelectedVendor = filter.VendorId.HasValue
                ? await _projectContractService.GetVendorLookupOptionByIdAsync(filter.VendorId.Value, cancellationToken)
                : null;
        }

        private async Task PopulateLookupViewDataAsync(ProjectContractEditDto model, CancellationToken cancellationToken)
        {
            ViewBag.ContractTypeOptions = ToCodeSelectList(
                await _projectContractService.GetContractTypeOptionsAsync(cancellationToken),
                model.ContractTypeCode,
                true);

            ViewBag.ContractStatusOptions = ToCodeSelectList(
                await _projectContractService.GetContractStatusOptionsAsync(cancellationToken),
                model.ContractStatusCode,
                true);

            ViewBag.CurrencyOptions = ToSelectList(
                await _projectContractService.GetCurrencyOptionsAsync(cancellationToken),
                model.CurrencyId.HasValue ? (long?)model.CurrencyId.Value : null,
                true);

            ViewBag.ProjectOptions = await BuildProjectOptionsAsync(model, cancellationToken);
            ViewBag.OwnerVendorOptions = await BuildVendorOptionsAsync(model.OwnerVendorId, cancellationToken);
            ViewBag.ContractVendorOptions = await BuildVendorOptionsAsync(model.ContractVendorId, cancellationToken);
            ViewBag.VendorOptions = await BuildVendorOptionsAsync(model.VendorId, cancellationToken);
        }

        private async Task<List<SelectListItem>> BuildProjectOptionsAsync(ProjectContractEditDto model, CancellationToken cancellationToken)
        {
            var result = new List<SelectListItem>();
            var projectOptions = await _projectContractService.SearchProjectLookupOptionsAsync(null, 50, cancellationToken);

            foreach (var project in projectOptions)
            {
                result.Add(new SelectListItem
                {
                    Value = project.Id.ToString(),
                    Text = project.Name,
                    Selected = model.ProjectId > 0 && project.Id == model.ProjectId
                });
            }

            if (model.ProjectId > 0 && result.All(x => x.Value != model.ProjectId.ToString()))
            {
                var selectedProject = await _projectContractService.GetProjectLookupOptionByIdAsync(model.ProjectId, cancellationToken);
                if (selectedProject != null)
                {
                    result.Insert(0, new SelectListItem
                    {
                        Value = selectedProject.Id.ToString(),
                        Text = selectedProject.Name,
                        Selected = true
                    });
                }
            }

            return result;
        }

        private async Task<List<SelectListItem>> BuildVendorOptionsAsync(int? vendorId, CancellationToken cancellationToken)
        {
            var result = new List<SelectListItem>();
            if (!vendorId.HasValue)
            {
                return result;
            }

            var vendor = await _projectContractService.GetVendorLookupOptionByIdAsync(vendorId.Value, cancellationToken);
            if (vendor != null)
            {
                result.Add(new SelectListItem
                {
                    Value = vendor.Id.ToString(),
                    Text = vendor.Name,
                    Selected = true
                });
            }

            return result;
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

        private static List<SelectListItem> ToSelectList(IReadOnlyList<LookupOptionDto> items, long? selectedValue, bool includeEmpty = false)
        {
            var result = new List<SelectListItem>();
            if (includeEmpty)
            {
                result.Add(new SelectListItem { Value = string.Empty, Text = "請選擇" });
            }

            result.AddRange(items.Select(x => new SelectListItem
            {
                Value = x.Id.ToString(),
                Text = string.IsNullOrWhiteSpace(x.Code) ? x.Name : $"{x.Name}（{x.Code}）",
                Selected = selectedValue.HasValue && x.Id == selectedValue.Value
            }));

            return result;
        }

        private static void NormalizeSensitiveSort(
            ProjectContractListFilterDto filter,
            bool canViewContractAmounts,
            bool canViewBillingPayments)
        {
            var sortField = (filter.SortField ?? string.Empty).Trim();
            var contractAmountSort = sortField.Equals("ContractAmount", StringComparison.OrdinalIgnoreCase)
                || sortField.Equals("TotalAmount", StringComparison.OrdinalIgnoreCase)
                || sortField.Equals("ChangeAmount", StringComparison.OrdinalIgnoreCase)
                || sortField.Equals("FinalContractAmount", StringComparison.OrdinalIgnoreCase);
            var billingSort = sortField.Equals("BilledAmount", StringComparison.OrdinalIgnoreCase)
                || sortField.Equals("BillingPercent", StringComparison.OrdinalIgnoreCase);

            if ((contractAmountSort && !canViewContractAmounts) || (billingSort && !canViewBillingPayments))
            {
                filter.SortField = "Id";
                filter.SortDirection = "desc";
            }
        }

        private static void ApplyContractFinancialAccess(
            ProjectContractListItemDto model,
            ProjectPagePermissions permissions)
        {
            if (!permissions.CanViewContractAmounts)
            {
                model.OriginalAmount = null;
                model.TaxAmount = null;
                model.TotalAmount = null;
                model.ContractAmount = null;
                model.ChangeAmount = null;
                model.FinalContractAmount = null;
                model.GuaranteeAmount = null;
            }

            if (!permissions.CanViewBudgetCosts)
            {
                model.BudgetAmount = null;
            }

            if (!permissions.CanViewBillingPayments)
            {
                model.BilledAmount = null;
                model.BillingPercent = null;
                model.InvoiceCount = null;
                model.BillingPeriodCount = null;
            }
        }

        private static string NormalizeContractTypeCode(string? contractTypeCode)
        {
            if (string.IsNullOrWhiteSpace(contractTypeCode))
            {
                return string.Empty;
            }

            var normalized = contractTypeCode.Trim().ToUpperInvariant();
            return normalized switch
            {
                "OWNER" => "OWNER",
                "SUBCONTRACT" => "SUBCONTRACT",
                "PURCHASE" => "PURCHASE",
                "SERVICE" => "SERVICE",
                "OTHER" => "OTHER",
                _ => string.Empty
            };
        }

        private static string GetScopeTitle(string? contractTypeCode)
        {
            return NormalizeContractTypeCode(contractTypeCode) switch
            {
                "OWNER" => "上包合約",
                "SUBCONTRACT" => "下包合約",
                "PURCHASE" => "採購合約",
                "SERVICE" => "服務合約",
                _ => "合約總覽"
            };
        }

        private static string GetScopeDescription(string? contractTypeCode)
        {
            return NormalizeContractTypeCode(contractTypeCode) switch
            {
                "OWNER" => "集中維護業主 / 客戶端合約，可作為後續請款、保證款與保固追蹤依據。",
                "SUBCONTRACT" => "集中維護下包、分包與承攬廠商合約，可作為後續估驗、付款與文件檢核依據。",
                "PURCHASE" => "集中維護採購相關合約，可作為後續採購單、驗收與付款追蹤依據。",
                "SERVICE" => "集中維護服務類合約，可作為後續服務請款、付款與文件追蹤依據。",
                _ => "集中維護上包、下包、採購與服務合約；專案明細僅提供唯讀檢視。"
            };
        }

        private async Task<bool> IsFormalProjectStageAsync(int projectId, CancellationToken cancellationToken)
        {
            var project = await _projectService.GetByIdAsync(projectId, cancellationToken);
            return IsFormalProjectStage(project);
        }

        private static bool IsFormalProjectStage(ProjectDto? project)
        {
            var normalized = string.IsNullOrWhiteSpace(project?.ProjectStageCode)
                ? "EXECUTING"
                : project.ProjectStageCode.Trim().ToUpperInvariant();

            return normalized == "CONTRACTED" || normalized == "EXECUTING" || normalized == "CLOSED";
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
