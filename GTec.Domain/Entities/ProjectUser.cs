namespace GTec.Domain.Entities
{
    public class ProjectUser
    {
        // 外鍵：專案 Id（md.Project.Id）
        public int ProjectId { get; set; }

        // 外鍵：使用者 Id（AspNetUsers.Id）
        public string UserId { get; set; } = null!;

        // 專案角色（之後可以擴展：PM, Engineer, Purchasing, Viewer...）
        public string? Role { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
