using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public sealed class AttachmentExternalShareConfiguration : IEntityTypeConfiguration<AttachmentExternalShare>
{
    public void Configure(EntityTypeBuilder<AttachmentExternalShare> builder)
    {
        builder.ToTable("AttachmentExternalShare", "doc");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.TokenHash).IsRequired().HasColumnType("char(64)");
        builder.Property(x => x.CreatedByUserId).IsRequired().HasColumnType("nvarchar(450)");
        builder.Property(x => x.CreatedAt).IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        builder.Property(x => x.ExpiresAt).IsRequired();
        builder.Property(x => x.IsEnabled).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.AccessCount).IsRequired().HasDefaultValue(0);
        builder.Property(x => x.LastAccessIpAddress).HasColumnType("varchar(45)");
        builder.Property(x => x.RevokedByUserId).HasColumnType("nvarchar(450)");
        builder.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("UX_AttachmentExternalShare_TokenHash");
        builder.HasIndex(x => new { x.FileMasterId, x.CreatedByUserId, x.IsEnabled, x.ExpiresAt })
            .HasDatabaseName("IX_AttachmentExternalShare_File_User_Active_Expiry");
        builder.HasOne(x => x.FileMaster).WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Cascade);
    }
}
