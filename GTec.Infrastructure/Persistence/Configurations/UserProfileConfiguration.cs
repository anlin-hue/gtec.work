using GTec.Domain.Entities;
using GTec.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
    {
        public void Configure(EntityTypeBuilder<UserProfile> builder)
        {
            builder.ToTable("UserProfile", "org");

            // 主鍵：UserId（同時也是 FK 到 AspNetUsers.Id）
            builder.HasKey(p => p.UserId);

            builder.Property(p => p.UserId)
                   .IsRequired()
                   .HasMaxLength(450); // AspNetUsers.Id 預設 nvarchar(450)

            builder.Property(p => p.DisplayNameOverride)
                   .HasMaxLength(100);

            builder.Property(p => p.AvatarUrl)
                   .HasMaxLength(500);

            builder.Property(p => p.PreferredLanguage)
                   .HasMaxLength(20);

            builder.Property(p => p.IsActive)
                   .HasDefaultValue(true);

            builder.Property(p => p.CreatedAt)
                   .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(p => p.UpdatedAt)
                   .IsRequired(false);

            builder.HasIndex(p => p.EmployeeId)
                   .IsUnique()
                   .HasFilter("[EmployeeId] IS NOT NULL")
                   .HasDatabaseName("UX_UserProfile_EmployeeId");

            // 與 Identity User 做 1:1 關聯
            builder.HasOne(p => p.User)
                   .WithOne()
                   .HasForeignKey<UserProfile>(p => p.UserId)
                   .OnDelete(DeleteBehavior.Cascade);

            // 與 Employee 做 0..1 對應；Employee 不因 UserProfile 刪除而連動刪除。
            builder.HasOne(p => p.Employee)
                   .WithOne()
                   .HasForeignKey<UserProfile>(p => p.EmployeeId)
                   .OnDelete(DeleteBehavior.SetNull);
        }
    }
}
