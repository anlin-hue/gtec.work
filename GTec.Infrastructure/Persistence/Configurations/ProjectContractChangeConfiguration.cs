using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectContractChangeConfiguration : IEntityTypeConfiguration<ProjectContractChange>
    {
        public void Configure(EntityTypeBuilder<ProjectContractChange> builder)
        {
            builder.ToTable("ProjectContractChange", "prj", tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("CK_ProjectContractChange_ChangeAmount_Range", "[ChangeAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContractChange_OriginalContractAmount_Range", "[OriginalContractAmount] IS NULL OR [OriginalContractAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContractChange_NewContractAmount_Range", "[NewContractAmount] IS NULL OR [NewContractAmount] >= 0");
            });
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnType("int").ValueGeneratedOnAdd();
            builder.Property(x => x.ProjectContractId).HasColumnType("int").IsRequired();
            builder.Property(x => x.ChangeNo).IsRequired().HasMaxLength(50);
            builder.Property(x => x.ChangeTypeCode).IsRequired().HasMaxLength(50);
            builder.Property(x => x.ChangeAmount).HasPrecision(18, 2);
            builder.Property(x => x.OriginalContractAmount).HasPrecision(18, 2);
            builder.Property(x => x.NewContractAmount).HasPrecision(18, 2);
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedById).HasColumnType("int");
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasColumnType("int");
            builder.Property(x => x.DeletedById).HasColumnType("int");
            builder.HasIndex(x => new { x.ProjectContractId, x.ChangeNo }).HasDatabaseName("IX_ProjectContractChange_Contract_ChangeNo");
            builder.HasOne<ProjectContract>().WithMany().HasForeignKey(x => x.ProjectContractId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
