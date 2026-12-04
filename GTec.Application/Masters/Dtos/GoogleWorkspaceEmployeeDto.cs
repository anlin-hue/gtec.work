namespace GTec.Application.Masters.Dtos
{
    public class GoogleWorkspaceEmployeeDto
    {
        public string? GwsUserId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? DepartmentId { get; set; }
        public string? JobTitle { get; set; }
        public string? Mobile { get; set; }
        public string? GwsOrgUnitPath { get; set; }
        public bool IsSuspended { get; set; }
    }
}
