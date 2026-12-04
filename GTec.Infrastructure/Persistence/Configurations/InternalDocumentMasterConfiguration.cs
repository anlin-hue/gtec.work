using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class InternalDocumentMasterConfiguration : IEntityTypeConfiguration<InternalDocumentMaster>
    {
        public void Configure(EntityTypeBuilder<InternalDocumentMaster> builder)
        {
            builder.ToTable("InternalDocumentMaster", "doc");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.SupportTypeCode).HasMaxLength(50);
            builder.Property(x => x.DocumentCode).HasMaxLength(80);
            builder.Property(x => x.DocumentName).HasMaxLength(200).IsRequired();
            builder.Property(x => x.DocumentNameEn).HasMaxLength(200);
            builder.Property(x => x.DocumentType).HasMaxLength(30).IsRequired();
            builder.Property(x => x.CurrentVersionNo).HasMaxLength(50);
            builder.Property(x => x.Status).HasMaxLength(30).IsRequired();
            builder.Property(x => x.AccessScope).HasMaxLength(30).IsRequired();
            builder.Property(x => x.Description).HasMaxLength(4000);
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.DeletedById).HasMaxLength(450);
            builder.HasOne(x => x.Category).WithMany(x => x.Documents).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.OwnerDepartment).WithMany().HasForeignKey(x => x.OwnerDepartmentId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.OwnerEmployee).WithMany().HasForeignKey(x => x.OwnerEmployeeId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.ParentIsoDocument).WithMany().HasForeignKey(x => x.ParentIsoDocumentId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.ParentInternalDocument).WithMany(x => x.RelatedForms).HasForeignKey(x => x.ParentInternalDocumentId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.CurrentVersion).WithMany().HasForeignKey(x => x.CurrentVersionId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(x => x.DocumentCode).IsUnique().HasFilter("[DocumentCode] IS NOT NULL AND [DocumentCode] <> N'' AND [DeletedAt] IS NULL");
            builder.HasIndex(x => new { x.DocumentType, x.Status, x.IsActive });
            builder.HasIndex(x => new { x.CategoryId, x.SortOrder });
            builder.HasIndex(x => new { x.ParentIsoDocumentId, x.DocumentType, x.IsActive }).HasDatabaseName("IX_InternalDocumentMaster_ParentIsoDocument_Form_Active");
            builder.HasIndex(x => new { x.ParentInternalDocumentId, x.DocumentType, x.IsActive, x.SortOrder }).HasDatabaseName("IX_InternalDocumentMaster_ParentInternalDocument_Form_Active_Sort");
        }
    }
}
