using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class SoftwareAssignmentConfiguration : IEntityTypeConfiguration<SoftwareAssignment>
    {
        public void Configure(EntityTypeBuilder<SoftwareAssignment> builder)
        {
            builder.ToTable("SoftwareAssignment", "asset", table =>
            {
                table.HasCheckConstraint("CK_SoftwareAssignment_Dates", "[UnassignedAt] IS NULL OR [AssignedAt] <= [UnassignedAt]");
                table.HasCheckConstraint("CK_SoftwareAssignment_Target", "[DeviceAssetId] IS NOT NULL OR [AssignedEmployeeId] IS NOT NULL OR [AssetLocationId] IS NOT NULL");
            });

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.AssignedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.Remarks).HasMaxLength(1000);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => new { x.SoftwareLicenseId, x.IsActive }).HasDatabaseName("IX_SoftwareAssignment_License_Active");
            builder.HasIndex(x => new { x.DeviceAssetId, x.IsActive }).HasDatabaseName("IX_SoftwareAssignment_Device_Active");
            builder.HasIndex(x => new { x.AssignedEmployeeId, x.IsActive }).HasDatabaseName("IX_SoftwareAssignment_Employee_Active");
            builder.HasIndex(x => x.ProjectId).HasDatabaseName("IX_SoftwareAssignment_ProjectId");

            builder.HasOne(x => x.SoftwareLicense)
                .WithMany(x => x.Assignments)
                .HasForeignKey(x => x.SoftwareLicenseId)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();

            builder.HasOne(x => x.DeviceAsset)
                .WithMany()
                .HasForeignKey(x => x.DeviceAssetId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.AssignedEmployee)
                .WithMany()
                .HasForeignKey(x => x.AssignedEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.AssetLocation)
                .WithMany()
                .HasForeignKey(x => x.AssetLocationId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.Project)
                .WithMany()
                .HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
