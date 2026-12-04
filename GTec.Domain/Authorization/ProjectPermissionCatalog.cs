namespace GTec.Domain.Authorization
{
    /// <summary>
    /// 專案範圍功能權限代碼。
    /// 這些代碼可同時由 Site Role 的 auth.RolePermission 與未來的 ProjectMemberRolePermission 使用。
    /// </summary>
    public static class ProjectPermissionCodes
    {
        // 專案範圍讀取權限：系統角色可授予跨專案讀取；有效 ProjectMember 由授權服務自動取得所屬專案讀取。
        public const string ViewProjectDetails = "Project.Projects.Details";
        public const string ViewContracts = "Project.Contracts.View";

        public const string EditProject = "Project.Projects.Edit";
        public const string ChangeProjectStatus = "Project.Projects.ChangeStatus";
        public const string ConvertBidToFormal = "Project.Projects.ConvertBid";
        public const string ManageMembers = "Project.Members.Manage";
        public const string ManageProgress = "Project.Progress.Manage";
        public const string ManageContracts = "Project.Contracts.Manage";
        public const string ManageContractChanges = "Project.ContractChanges.Manage";
        public const string ManageContractValuations = "Project.ContractValuations.Manage";
        public const string ManageContractBillings = "Project.ContractBillings.Manage";
        public const string ManageContractFiles = "Project.ContractFiles.Manage";
        public const string ManageBudgets = "Project.Budgets.Manage";
        public const string ApproveBudgets = "Project.Budgets.Approve";
        public const string ManagePhotos = "Project.Photos.Manage";
        public const string ManageDocuments = "Project.Documents.Manage";
        public const string ExportReports = "Project.Reports.Export";

        // 236：財務敏感資料讀取權限。專案成員可進入總覽，但敏感金額須另行授權。
        public const string ViewContractAmounts = "Project.Financial.ContractAmounts.View";
        public const string ViewBudgetCosts = "Project.Financial.BudgetCosts.View";
        public const string ViewBillingPayments = "Project.Financial.BillingPayments.View";
        public const string ViewProfitMargin = "Project.Financial.ProfitMargin.View";

        // 238：合約／請購資料列可見範圍。Project 範圍高於 Own；全域 Site Role 由授權服務判定為 All。
        public const string ViewOwnContracts = "Project.Contracts.Scope.Own";
        public const string ViewProjectContracts = "Project.Contracts.Scope.Project";
        public const string ViewOwnPurchaseRequests = "Procurement.PurchaseRequests.Scope.Own";
        public const string ViewProjectPurchaseRequests = "Procurement.PurchaseRequests.Scope.Project";
        public const string ViewSubmittedPurchaseRequests = "Procurement.PurchaseRequests.Scope.SubmittedAll";

        // 既有 Site Permission 納入 ProjectMemberRole 矩陣，供單一 ProjectId 內的請購流程授權。
        public const string ViewPurchaseRequests = "Procurement.PurchaseRequests.View";
        public const string CreatePurchaseRequests = "Procurement.PurchaseRequests.Create";
        public const string EditPurchaseRequests = "Procurement.PurchaseRequests.Edit";
        public const string DeletePurchaseRequests = "Procurement.PurchaseRequests.Delete";
        public const string ApprovePurchaseRequests = "Procurement.PurchaseRequests.Approve";
        public const string RejectPurchaseRequests = "Procurement.PurchaseRequests.Reject";
        public const string CancelPurchaseRequests = "Procurement.PurchaseRequests.Cancel";
        public const string ConfirmPaperApprovalPurchaseRequests = "Procurement.PurchaseRequests.PaperApproval.Confirm";
        public const string ReturnPaperApprovalPurchaseRequests = "Procurement.PurchaseRequests.PaperApproval.Return";
        public const string ProcessPurchaseRequests = "Procurement.PurchaseRequests.Process";
        public const string ViewProcurementCases = "Procurement.Cases.View";
        public const string ProcessProcurementCases = "Procurement.Cases.Process";
        public const string ConvertProcurementCaseToProjectContract = "Procurement.Cases.ConvertToProjectContract";
    }

    public sealed class ProjectPermissionDefinition
    {
        public int Id { get; init; }
        public string ModuleCode { get; init; } = "Project";
        public string PermissionCode { get; init; } = string.Empty;
        public string PermissionName { get; init; } = string.Empty;
        public string ShortName { get; init; } = string.Empty;
        public string GroupName { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        public bool IsExistingPermission { get; init; }
    }

    /// <summary>
    /// 238 專案功能權限目錄。
    /// 包含專案操作、財務敏感資料、請購流程與合約／請購資料範圍權限。
    /// </summary>
    public static class ProjectPermissionCatalog
    {
        public static IReadOnlyList<ProjectPermissionDefinition> MatrixPermissions { get; } = new[]
        {
            Define(40, ProjectPermissionCodes.EditProject, "編輯專案基本資料", "基本資料", "專案核心", "修改既有專案的基本資料與核心人員欄位。", 930, true),
            Define(79, ProjectPermissionCodes.ChangeProjectStatus, "管理專案狀態流程", "狀態流程", "專案核心", "執行備標送審、得標、未得標、取消及正式專案開始執行等狀態流程。", 945),
            Define(80, ProjectPermissionCodes.ConvertBidToFormal, "備標轉正式專案", "備標轉正式", "專案核心", "將已得標的備標專案轉換為正式專案。", 950),
            Define(81, ProjectPermissionCodes.ManageMembers, "管理專案成員", "成員", "人員與進度", "新增、修改、停用專案成員及其多重專案角色。", 970),
            Define(82, ProjectPermissionCodes.ManageProgress, "管理專案進度", "進度", "人員與進度", "套用進度範本並新增、修改或刪除專案進度及進度紀錄。", 980),
            Define(83, ProjectPermissionCodes.ManageContracts, "管理專案合約", "合約", "合約與財務", "新增、修改或刪除專案合約及其基本資料。", 990),
            Define(84, ProjectPermissionCodes.ManageContractChanges, "管理合約變更", "合約變更", "合約與財務", "新增、修改或刪除專案合約變更紀錄。", 1000),
            Define(85, ProjectPermissionCodes.ManageContractValuations, "管理合約計價", "計價", "合約與財務", "新增、修改或刪除專案合約估驗計價紀錄。", 1010),
            Define(86, ProjectPermissionCodes.ManageContractBillings, "管理合約請款", "請款", "合約與財務", "新增、修改或刪除專案合約請款與收款紀錄。", 1020),
            Define(87, ProjectPermissionCodes.ManageContractFiles, "管理合約檔案", "合約檔案", "合約與財務", "上傳或移除請採購單、合約、估驗、保固及尾款等合約檔案。", 1030),
            Define(88, ProjectPermissionCodes.ManageBudgets, "管理專案預算", "預算", "預算", "建立、複製、修改、送審或取消預算版本與預算項目。", 1040),
            Define(89, ProjectPermissionCodes.ApproveBudgets, "核定專案預算", "預算核定", "預算", "核准、鎖定及設定目前使用中的專案預算版本。", 1050),
            Define(90, ProjectPermissionCodes.ManagePhotos, "管理專案相簿", "相簿", "文件與影像", "建立相簿、上傳或修改照片、設定封面及移除照片。", 1060),
            Define(91, ProjectPermissionCodes.ManageDocuments, "管理專案文件", "專案文件", "文件與影像", "上傳、分類或移除一般專案文件；ISO 紀錄文件仍遵循 ISO 文件權限。", 1070),
            Define(92, ProjectPermissionCodes.ExportReports, "匯出專案報表", "報表匯出", "報表", "匯出專案、合約、財務、預算、文件與照片等報表；敏感金額仍受財務讀取權限限制。", 1080),
            Define(93, ProjectPermissionCodes.ViewContractAmounts, "檢視合約金額", "合約金額", "財務敏感資料", "檢視投標金額、收入端與下包合約金額、追加減及變更後合約金額。", 1090),
            Define(94, ProjectPermissionCodes.ViewBudgetCosts, "檢視預算與成本", "預算／成本", "財務敏感資料", "檢視目前預算、成本投入、預算差異、單價與成本分類明細。", 1100),
            Define(95, ProjectPermissionCodes.ViewBillingPayments, "檢視請款與收付款", "請款／收款", "財務敏感資料", "檢視請款、收款、估驗、付款、應收應付與相關執行率。", 1110),
            Define(96, ProjectPermissionCodes.ViewProfitMargin, "檢視毛利資訊", "毛利／毛利率", "財務敏感資料", "檢視預估毛利、預算毛利、毛利差異及毛利率。", 1120),
            Define(97, ProjectPermissionCodes.ViewOwnContracts, "僅檢視本人建立的合約", "合約：本人", "資料範圍", "合約清單、明細、變更、計價、請款與附件僅限本人建立的合約。", 1130),
            Define(98, ProjectPermissionCodes.ViewProjectContracts, "檢視專案全部合約", "合約：專案", "資料範圍", "可檢視所屬專案內全部合約；此範圍優先於本人範圍。", 1140),
            Define(42, ProjectPermissionCodes.ViewPurchaseRequests, "檢視請購單", "請購檢視", "請購流程", "在授權的專案資料範圍內檢視請購單清單與明細。", 1150, true, "Procurement"),
            Define(43, ProjectPermissionCodes.CreatePurchaseRequests, "新增請購單", "請購新增", "請購流程", "在所屬專案建立請購單草稿。", 1160, true, "Procurement"),
            Define(44, ProjectPermissionCodes.EditPurchaseRequests, "編輯請購單", "請購編輯", "請購流程", "依資料範圍修改、送審請購單。", 1170, true, "Procurement"),
            Define(45, ProjectPermissionCodes.DeletePurchaseRequests, "刪除請購單", "請購刪除", "請購流程", "依資料範圍刪除或停用請購單。", 1180, true, "Procurement"),
            Define(46, ProjectPermissionCodes.ApprovePurchaseRequests, "核准請購單", "請購核准", "請購流程", "依資料範圍核准請購單。", 1190, true, "Procurement"),
            Define(47, ProjectPermissionCodes.RejectPurchaseRequests, "駁回請購單", "請購駁回", "請購流程", "依資料範圍駁回請購單。", 1200, true, "Procurement"),
            Define(48, ProjectPermissionCodes.CancelPurchaseRequests, "取消請購單", "請購取消", "請購流程", "依資料範圍取消請購單。", 1210, true, "Procurement"),
            Define(99, ProjectPermissionCodes.ViewOwnPurchaseRequests, "僅檢視本人請購單", "請購：本人", "資料範圍", "請購清單、明細與流程僅限 RequesterId 為目前登入者的資料。", 1220, moduleCode: "Procurement"),
            Define(100, ProjectPermissionCodes.ViewProjectPurchaseRequests, "檢視專案全部請購單", "請購：專案", "資料範圍", "可檢視所屬專案內全部請購單；此範圍優先於本人範圍。", 1230, moduleCode: "Procurement")
        };

        public static IReadOnlyList<ProjectPermissionDefinition> NewPermissions { get; } =
            MatrixPermissions.Where(x => !x.IsExistingPermission).ToArray();

        public static IReadOnlyList<string> PermissionCodes { get; } =
            MatrixPermissions.Select(x => x.PermissionCode).ToArray();

        private static ProjectPermissionDefinition Define(
            int id,
            string permissionCode,
            string permissionName,
            string shortName,
            string groupName,
            string description,
            int sortOrder,
            bool isExistingPermission = false,
            string moduleCode = "Project")
        {
            return new ProjectPermissionDefinition
            {
                Id = id,
                ModuleCode = moduleCode,
                PermissionCode = permissionCode,
                PermissionName = permissionName,
                ShortName = shortName,
                GroupName = groupName,
                Description = description,
                SortOrder = sortOrder,
                IsExistingPermission = isExistingPermission
            };
        }
    }

    public sealed class ProjectMemberRolePermissionPreset
    {
        public string RoleCode { get; init; } = string.Empty;
        public string Summary { get; init; } = string.Empty;
        public IReadOnlyList<string> PermissionCodes { get; init; } = Array.Empty<string>();
    }

    /// <summary>
    /// 十二種 PROJECT_MEMBER_ROLE 的建議預設矩陣。
    /// 238 更新規格：加入合約／請購 Own、Project 資料範圍與請購流程角色矩陣。
    /// </summary>
    public static class ProjectMemberRolePermissionMatrix
    {
        private static readonly string[] ProjectWideAll = ProjectPermissionCatalog.PermissionCodes
            .Where(x => !string.Equals(x, ProjectPermissionCodes.ViewOwnContracts, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(x, ProjectPermissionCodes.ViewOwnPurchaseRequests, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        private static readonly string[] OwnPurchaseRequestWorkflow =
        {
            ProjectPermissionCodes.ViewPurchaseRequests,
            ProjectPermissionCodes.CreatePurchaseRequests,
            ProjectPermissionCodes.EditPurchaseRequests,
            ProjectPermissionCodes.CancelPurchaseRequests,
            ProjectPermissionCodes.ViewOwnPurchaseRequests
        };

        public static IReadOnlyList<ProjectMemberRolePermissionPreset> Presets { get; } = new[]
        {
            Preset("PM", "專案整體管理；合約與請購皆為所屬專案全部資料，具完整請購流程權限。",
                ProjectWideAll),

            Preset("SITE_MANAGER", "負責現場進度、照片與文件；合約及請購僅限本人資料。",
                ProjectPermissionCodes.ManageProgress,
                ProjectPermissionCodes.ManagePhotos,
                ProjectPermissionCodes.ManageDocuments,
                ProjectPermissionCodes.ExportReports,
                ProjectPermissionCodes.ViewOwnContracts,
                OwnPurchaseRequestWorkflow),

            Preset("ASSISTANT", "專案助理具專案完整操作；合約與請購可檢視所屬專案全部資料，請購不含核准／駁回／刪除。",
                ProjectPermissionCatalog.PermissionCodes
                    .Where(x => !string.Equals(x, ProjectPermissionCodes.ViewOwnContracts, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(x, ProjectPermissionCodes.ViewOwnPurchaseRequests, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(x, ProjectPermissionCodes.DeletePurchaseRequests, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(x, ProjectPermissionCodes.ApprovePurchaseRequests, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(x, ProjectPermissionCodes.RejectPurchaseRequests, StringComparison.OrdinalIgnoreCase))
                    .ToArray()),

            Preset("ENGINEER", "負責進度、合約檔案、照片與文件；合約為專案範圍，請購僅限本人資料。",
                ProjectPermissionCodes.ManageProgress,
                ProjectPermissionCodes.ManageContractFiles,
                ProjectPermissionCodes.ManagePhotos,
                ProjectPermissionCodes.ManageDocuments,
                ProjectPermissionCodes.ExportReports,
                ProjectPermissionCodes.ViewProjectContracts,
                OwnPurchaseRequestWorkflow),

            Preset("PURCHASING", "負責採購合約與請購全流程；合約、請購皆可處理所屬專案全部資料，不可看毛利。",
                ProjectPermissionCodes.ManageContracts,
                ProjectPermissionCodes.ManageContractChanges,
                ProjectPermissionCodes.ManageContractFiles,
                ProjectPermissionCodes.ManageBudgets,
                ProjectPermissionCodes.ExportReports,
                ProjectPermissionCodes.ViewContractAmounts,
                ProjectPermissionCodes.ViewBudgetCosts,
                ProjectPermissionCodes.ViewBillingPayments,
                ProjectPermissionCodes.ViewProjectContracts,
                ProjectPermissionCodes.ViewPurchaseRequests,
                ProjectPermissionCodes.CreatePurchaseRequests,
                ProjectPermissionCodes.EditPurchaseRequests,
                ProjectPermissionCodes.DeletePurchaseRequests,
                ProjectPermissionCodes.ApprovePurchaseRequests,
                ProjectPermissionCodes.RejectPurchaseRequests,
                ProjectPermissionCodes.CancelPurchaseRequests,
                ProjectPermissionCodes.ViewProjectPurchaseRequests),

            Preset("COST_CONTROL", "負責合約成本、計價、請款、預算與毛利分析；合約及請購為專案範圍。",
                ProjectPermissionCodes.ManageContracts,
                ProjectPermissionCodes.ManageContractChanges,
                ProjectPermissionCodes.ManageContractValuations,
                ProjectPermissionCodes.ManageContractBillings,
                ProjectPermissionCodes.ManageBudgets,
                ProjectPermissionCodes.ExportReports,
                ProjectPermissionCodes.ViewContractAmounts,
                ProjectPermissionCodes.ViewBudgetCosts,
                ProjectPermissionCodes.ViewBillingPayments,
                ProjectPermissionCodes.ViewProfitMargin,
                ProjectPermissionCodes.ViewProjectContracts,
                ProjectPermissionCodes.ViewPurchaseRequests,
                ProjectPermissionCodes.ApprovePurchaseRequests,
                ProjectPermissionCodes.RejectPurchaseRequests,
                ProjectPermissionCodes.ViewProjectPurchaseRequests),

            Preset("QAQC", "負責品質進度、照片與文件；合約及請購僅限本人資料。",
                ProjectPermissionCodes.ManageProgress,
                ProjectPermissionCodes.ManagePhotos,
                ProjectPermissionCodes.ManageDocuments,
                ProjectPermissionCodes.ExportReports,
                ProjectPermissionCodes.ViewOwnContracts,
                OwnPurchaseRequestWorkflow),

            Preset("SAFETY", "負責職安衛進度、照片與文件；合約及請購僅限本人資料。",
                ProjectPermissionCodes.ManageProgress,
                ProjectPermissionCodes.ManagePhotos,
                ProjectPermissionCodes.ManageDocuments,
                ProjectPermissionCodes.ExportReports,
                ProjectPermissionCodes.ViewOwnContracts,
                OwnPurchaseRequestWorkflow),

            Preset("DOCUMENT_CONTROL", "負責合約檔案與專案文件；合約為專案範圍，請購僅限本人資料。",
                ProjectPermissionCodes.ManageContractFiles,
                ProjectPermissionCodes.ManageDocuments,
                ProjectPermissionCodes.ExportReports,
                ProjectPermissionCodes.ViewProjectContracts,
                OwnPurchaseRequestWorkflow),

            Preset("FINANCE", "負責估驗、請款、付款與財務查詢；合約及請購為專案範圍，可核准或駁回請購。",
                ProjectPermissionCodes.ManageContractValuations,
                ProjectPermissionCodes.ManageContractBillings,
                ProjectPermissionCodes.ManageContractFiles,
                ProjectPermissionCodes.ExportReports,
                ProjectPermissionCodes.ViewContractAmounts,
                ProjectPermissionCodes.ViewBudgetCosts,
                ProjectPermissionCodes.ViewBillingPayments,
                ProjectPermissionCodes.ViewProfitMargin,
                ProjectPermissionCodes.ViewProjectContracts,
                ProjectPermissionCodes.ViewPurchaseRequests,
                ProjectPermissionCodes.ApprovePurchaseRequests,
                ProjectPermissionCodes.RejectPurchaseRequests,
                ProjectPermissionCodes.ViewProjectPurchaseRequests),

            Preset("SALES", "負責備標與商務合約；合約為專案範圍，請購僅限本人資料。",
                ProjectPermissionCodes.EditProject,
                ProjectPermissionCodes.ChangeProjectStatus,
                ProjectPermissionCodes.ConvertBidToFormal,
                ProjectPermissionCodes.ManageContracts,
                ProjectPermissionCodes.ManageContractChanges,
                ProjectPermissionCodes.ManageContractFiles,
                ProjectPermissionCodes.ExportReports,
                ProjectPermissionCodes.ViewContractAmounts,
                ProjectPermissionCodes.ViewProjectContracts,
                OwnPurchaseRequestWorkflow),

            Preset("VIEWER", "有效專案成員可唯讀所屬專案；合約及請購只顯示本人資料。",
                ProjectPermissionCodes.ViewOwnContracts,
                ProjectPermissionCodes.ViewPurchaseRequests,
                ProjectPermissionCodes.ViewOwnPurchaseRequests)
        };

        public static ProjectMemberRolePermissionPreset? Find(string? roleCode)
        {
            if (string.IsNullOrWhiteSpace(roleCode))
            {
                return null;
            }

            return Presets.FirstOrDefault(x => string.Equals(x.RoleCode, roleCode, StringComparison.OrdinalIgnoreCase));
        }

        private static ProjectMemberRolePermissionPreset Preset(string roleCode, string summary, params object[] permissionGroups)
        {
            var permissionCodes = permissionGroups
                .SelectMany(x => x switch
                {
                    string code => new[] { code },
                    IEnumerable<string> codes => codes,
                    _ => Array.Empty<string>()
                })
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return new ProjectMemberRolePermissionPreset
            {
                RoleCode = roleCode,
                Summary = summary,
                PermissionCodes = permissionCodes
            };
        }
    }
}
