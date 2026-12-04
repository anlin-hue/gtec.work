using GTec.Domain.Authorization;

namespace GTec.Procurix.Web.Authorization
{
    public sealed class ProjectPagePermissions
    {
        public int ProjectId { get; init; }
        public bool ProjectExists { get; init; }
        public bool IsSystemAdministrator { get; init; }
        public IReadOnlySet<string> EffectivePermissionCodes { get; init; }
            = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public bool CanViewProjectDetails => Has(ProjectPermissionCodes.ViewProjectDetails);
        public bool CanViewContracts => Has(ProjectPermissionCodes.ViewContracts);

        public bool CanEditProject => Has(ProjectPermissionCodes.EditProject);
        public bool CanChangeProjectStatus => Has(ProjectPermissionCodes.ChangeProjectStatus);
        public bool CanConvertBidToFormal => Has(ProjectPermissionCodes.ConvertBidToFormal);
        public bool CanManageMembers => Has(ProjectPermissionCodes.ManageMembers);
        public bool CanManageProgress => Has(ProjectPermissionCodes.ManageProgress);
        public bool CanManageContracts => Has(ProjectPermissionCodes.ManageContracts);
        public bool CanManageContractChanges => Has(ProjectPermissionCodes.ManageContractChanges);
        public bool CanManageContractValuations => Has(ProjectPermissionCodes.ManageContractValuations);
        public bool CanManageContractBillings => Has(ProjectPermissionCodes.ManageContractBillings);
        public bool CanManageContractFiles => Has(ProjectPermissionCodes.ManageContractFiles);
        public bool CanManageBudgets => Has(ProjectPermissionCodes.ManageBudgets);
        public bool CanApproveBudgets => Has(ProjectPermissionCodes.ApproveBudgets);
        public bool CanManagePhotos => Has(ProjectPermissionCodes.ManagePhotos);
        public bool CanManageDocuments => Has(ProjectPermissionCodes.ManageDocuments);
        public bool CanExportReports => Has(ProjectPermissionCodes.ExportReports);

        public bool CanViewContractAmounts => Has(ProjectPermissionCodes.ViewContractAmounts);
        public bool CanViewBudgetCosts => Has(ProjectPermissionCodes.ViewBudgetCosts);
        public bool CanViewBillingPayments => Has(ProjectPermissionCodes.ViewBillingPayments);
        public bool CanViewProfitMargin => Has(ProjectPermissionCodes.ViewProfitMargin);
        public bool CanViewAnyFinancialData => CanViewContractAmounts || CanViewBudgetCosts || CanViewBillingPayments || CanViewProfitMargin;

        public bool Has(string permissionCode)
        {
            return ProjectExists
                && (IsSystemAdministrator || EffectivePermissionCodes.Contains(permissionCode));
        }

        public static ProjectPagePermissions FromSnapshot(ProjectAuthorizationSnapshot snapshot)
        {
            return new ProjectPagePermissions
            {
                ProjectId = snapshot.ProjectId,
                ProjectExists = snapshot.ProjectExists,
                IsSystemAdministrator = snapshot.IsSystemAdministrator,
                EffectivePermissionCodes = snapshot.EffectivePermissionCodes
            };
        }
    }
}
