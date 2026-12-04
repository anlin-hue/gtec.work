using GTec.Domain.Identity; // 加入 User 的 using
// TODO: 加入您在 GTec.Domain.Entities 中定義的其他實體的 using
// using GTec.Domain.Entities.Projects;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore; // 加入這個 using
using Microsoft.EntityFrameworkCore; // 加入這個 using
using System.Reflection; // 加入這個 using (如果稍後使用 ApplyConfigurationsFromAssembly)

namespace GTec.Infrastructure.Persistence // 確認命名空間是這個
{
    // 讓 ApplicationDbContext 繼承 IdentityDbContext<User>
    public class ApplicationDbContext : IdentityDbContext<User>
    {
        // 加入建構函式
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // TODO: 為您所有的 Domain Entities 加入 DbSet 屬性
        // 例如，如果您有一個 MaterialMaster 實體:
        // public DbSet<Project> Projects { get; set; } = null!;
        // public DbSet<WarehouseLocation> WarehouseLocations { get; set; } = null!;
        // ... 其他所有資料表對應的 DbSet

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder); // **非常重要**：務必呼叫基底類別的方法以正確設定 Identity 表格

            // TODO: 在這裡加入其他的 Fluent API 設定 (如果需要的話)
            // 例如設定複合主鍵、索引、欄位長度限制等
            // 如果您打算使用 IEntityTypeConfiguration，可以用下面這行來自動載入設定:
            // builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
        }
    }
}