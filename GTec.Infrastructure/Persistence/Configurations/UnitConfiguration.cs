using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class UnitConfiguration : IEntityTypeConfiguration<Unit>
    {
        public void Configure(EntityTypeBuilder<Unit> builder)
        {
            builder.ToTable("Unit", "cmn");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.UnitCode).HasColumnName("UnitCode").IsRequired().HasMaxLength(20);
            builder.Property(x => x.UnitName).HasColumnName("UnitName").IsRequired().HasMaxLength(50);
            builder.Property(x => x.DisplaySymbol).HasMaxLength(50);
            builder.Property(x => x.Category).HasMaxLength(30);
            builder.Property(x => x.Aliases).HasMaxLength(1000);
            builder.Property(x => x.OriginalValue).HasMaxLength(100);
            builder.Property(x => x.CreatedSource).HasMaxLength(50);
            builder.Property(x => x.IsAutoCreated).HasDefaultValue(false);
            builder.Property(x => x.SortOrder).HasDefaultValue(0);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.HasIndex(x => x.UnitCode).IsUnique().HasDatabaseName("UX_cmn_Unit_UnitCode");
            builder.HasIndex(x => new { x.IsActive, x.SortOrder, x.UnitCode }).HasDatabaseName("IX_cmn_Unit_Active_Order");
        }
    }
}
