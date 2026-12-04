using Microsoft.AspNetCore.Identity;

namespace GTec.Domain.Entities
{
    public class RolePermission
    {
        public string RoleId { get; set; } = null!;
        public int PermissionId { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CreatedById { get; set; }

        public IdentityRole Role { get; set; } = null!;
        public Permission Permission { get; set; } = null!;
    }
}
