using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class CommonCodeConfiguration : IEntityTypeConfiguration<CommonCode>
    {
        public void Configure(EntityTypeBuilder<CommonCode> builder)
        {
            builder.ToTable("CodeList", "cmn");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnType("int").ValueGeneratedOnAdd();
            builder.Property(x => x.CodeType).IsRequired().HasMaxLength(50);
            builder.Property(x => x.CodeGroup).HasMaxLength(50);
            builder.Property(x => x.Code).IsRequired().HasMaxLength(50);
            builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
            builder.Property(x => x.Description).HasMaxLength(255);
            builder.Property(x => x.SortOrder).HasDefaultValue(0);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedBy).HasColumnType("bigint");
            builder.Property(x => x.CreatedDate).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.LastModifiedBy).HasColumnType("bigint");
            builder.Property(x => x.LastModifiedDate).IsRequired(false);

            builder.HasIndex(x => new { x.CodeType, x.Code }).IsUnique();
            builder.HasIndex(x => new { x.CodeType, x.Name });
        }
    }
}
