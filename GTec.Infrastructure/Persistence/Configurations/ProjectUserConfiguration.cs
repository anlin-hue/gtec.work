using GTec.Domain.Entities;
using GTec.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectUserConfiguration : IEntityTypeConfiguration<ProjectUser>
    {
        public void Configure(EntityTypeBuilder<ProjectUser> builder)
        {
            // 資料表名稱與 schema：prj.ProjectUser
            builder.ToTable("ProjectUser", "prj");

            // 複合主鍵：一個 User 在同一個 Project 只能出現一次
            builder.HasKey(pu => new { pu.ProjectId, pu.UserId });

            // 欄位設定
            builder.Property(pu => pu.ProjectId)
                   .IsRequired();

            builder.Property(pu => pu.UserId)
                   .IsRequired()
                   .HasMaxLength(450); // 對應 AspNetUsers.Id

            builder.Property(pu => pu.Role)
                   .HasMaxLength(50);

            builder.Property(pu => pu.IsActive)
                   .HasDefaultValue(true);

            builder.Property(pu => pu.CreatedAt)
                   .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(pu => pu.UpdatedAt)
                   .IsRequired(false);

            // ★ FK：ProjectId → prj.Project.Id
            builder.HasOne<Project>()
                   .WithMany() // 目前不在 Project 上建立集合屬性
                   .HasForeignKey(pu => pu.ProjectId)
                   .OnDelete(DeleteBehavior.Cascade);

            // ★ FK：UserId → AspNetUsers.Id（Identity User）
            builder.HasOne<User>()
                   .WithMany() // 目前不在 User 上建立集合屬性
                   .HasForeignKey(pu => pu.UserId)
                   .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
