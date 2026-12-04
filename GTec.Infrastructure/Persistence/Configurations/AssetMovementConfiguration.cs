using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class AssetMovementConfiguration : IEntityTypeConfiguration<AssetMovement>
    {
        public void Configure(EntityTypeBuilder<AssetMovement> builder)
        {
            builder.ToTable("AssetMovement", "asset");

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.MovementDate).HasColumnType("date");
            builder.Property(x => x.Reason).IsRequired().HasMaxLength(500);
            builder.Property(x => x.Remarks).HasMaxLength(1000);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => new { x.AssetId, x.MovementDate, x.Id })
                .HasDatabaseName("IX_AssetMovement_Asset_MovementDate");

            builder.HasIndex(x => new { x.MovementTypeId, x.MovementDate })
                .HasDatabaseName("IX_AssetMovement_Type_MovementDate");

            builder.HasOne(x => x.Asset)
                .WithMany()
                .HasForeignKey(x => x.AssetId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.MovementType)
                .WithMany()
                .HasForeignKey(x => x.MovementTypeId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.FromCompany)
                .WithMany()
                .HasForeignKey(x => x.FromCompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.FromDepartment)
                .WithMany()
                .HasForeignKey(x => x.FromDepartmentId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.FromAssignedEmployee)
                .WithMany()
                .HasForeignKey(x => x.FromAssignedEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.FromAssetLocation)
                .WithMany()
                .HasForeignKey(x => x.FromAssetLocationId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.FromAssetStatus)
                .WithMany()
                .HasForeignKey(x => x.FromAssetStatusId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.ToCompany)
                .WithMany()
                .HasForeignKey(x => x.ToCompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.ToDepartment)
                .WithMany()
                .HasForeignKey(x => x.ToDepartmentId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.ToAssignedEmployee)
                .WithMany()
                .HasForeignKey(x => x.ToAssignedEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.ToAssetLocation)
                .WithMany()
                .HasForeignKey(x => x.ToAssetLocationId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.ToAssetStatus)
                .WithMany()
                .HasForeignKey(x => x.ToAssetStatusId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();
        }
    }
}
