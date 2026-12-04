namespace GTec.Application.Masters.Dtos
{
    public class EmployeeListItemDto
    {
        public int Id { get; set; }
        public string? EmployeeNo { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? DepartmentId { get; set; }
        public string? DepartmentName { get; set; }
        public string? JobTitle { get; set; }
        public string? Mobile { get; set; }
        public string? GwsUserId { get; set; }
        public string? GwsOrgUnitPath { get; set; }
        public DateTime? LastSyncedAt { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public bool IsGoogleWorkspaceSynced => !string.IsNullOrWhiteSpace(GwsUserId) || LastSyncedAt.HasValue;
    }
}
