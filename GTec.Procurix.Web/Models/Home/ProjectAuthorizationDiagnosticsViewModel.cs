using GTec.Application.Common.Authorization;
using GTec.Procurix.Web.Authorization;

namespace GTec.Procurix.Web.Models.Home
{
    public sealed class ProjectAuthorizationDiagnosticsViewModel
    {
        public string SelectedUserId { get; set; } = string.Empty;
        public int SelectedProjectId { get; set; }
        public List<ProjectAuthorizationUserOptionViewModel> Users { get; set; } = new();
        public List<ProjectAuthorizationProjectOptionViewModel> Projects { get; set; } = new();
        public ProjectAuthorizationSnapshot Snapshot { get; set; } = new();
        public ProjectDataScope ContractDataScope { get; set; }
        public ProjectDataScope PurchaseRequestDataScope { get; set; }
        public List<ProjectAuthorizationPermissionRowViewModel> Permissions { get; set; } = new();
    }

    public sealed class ProjectAuthorizationUserOptionViewModel
    {
        public string UserId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public int? EmployeeId { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed class ProjectAuthorizationProjectOptionViewModel
    {
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    public sealed class ProjectAuthorizationPermissionRowViewModel
    {
        public int Id { get; set; }
        public string GroupName { get; set; } = string.Empty;
        public string PermissionCode { get; set; } = string.Empty;
        public string PermissionName { get; set; } = string.Empty;
        public bool GrantedBySystemRole { get; set; }
        public bool GrantedByProjectRole { get; set; }
        public bool IsEffective { get; set; }
        public IReadOnlyList<string> Sources { get; set; } = Array.Empty<string>();
    }
}
