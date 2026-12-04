namespace GTec.Application.Project.Dtos
{
    public class ProjectMemberRoleListItemDto
    {
        public long Id { get; set; }
        public int MemberRoleId { get; set; }
        public string MemberRoleCode { get; set; } = string.Empty;
        public string MemberRoleName { get; set; } = string.Empty;
        public bool IsPrimary { get; set; }
        public bool IsActive { get; set; }
    }
}
