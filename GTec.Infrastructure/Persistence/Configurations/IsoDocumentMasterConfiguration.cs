using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class IsoDocumentMasterConfiguration : IEntityTypeConfiguration<IsoDocumentMaster>
    {
        public void Configure(EntityTypeBuilder<IsoDocumentMaster> builder)
        {
            builder.ToTable("DocumentMaster", "iso");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .ValueGeneratedOnAdd();

            builder.Property(x => x.DocumentCode)
                .IsRequired()
                .HasColumnType("nvarchar(80)");

            builder.Property(x => x.DocumentName)
                .IsRequired()
                .HasColumnType("nvarchar(200)");

            builder.Property(x => x.DocumentNameEn)
                .HasColumnType("nvarchar(250)");

            builder.Property(x => x.DocumentType)
                .IsRequired()
                .HasColumnType("nvarchar(30)");

            builder.Property(x => x.DocumentLevel)
                .IsRequired()
                .HasDefaultValue(2);

            builder.Property(x => x.ProcessCode)
                .HasColumnType("nvarchar(20)");

            builder.Property(x => x.FormNo)
                .HasColumnType("nvarchar(20)");

            builder.Property(x => x.ParentDocumentId)
                .IsRequired(false);

            builder.Property(x => x.CurrentVersionNo)
                .HasColumnType("nvarchar(20)");

            builder.Property(x => x.CurrentPublishDate)
                .HasColumnType("datetime2");

            builder.Property(x => x.CurrentEffectiveDate)
                .HasColumnType("datetime2");

            builder.Property(x => x.Status)
                .IsRequired()
                .HasColumnType("nvarchar(30)")
                .HasDefaultValue("Draft");

            builder.Property(x => x.IsForm)
                .IsRequired()
                .HasDefaultValue(false);

            builder.Property(x => x.IsDownloadable)
                .IsRequired()
                .HasDefaultValue(true);

            builder.Property(x => x.IsControlled)
                .IsRequired()
                .HasDefaultValue(true);

            builder.Property(x => x.NeedReview)
                .IsRequired()
                .HasDefaultValue(true);

            builder.Property(x => x.ReviewCycleMonths)
                .IsRequired(false);

            builder.Property(x => x.LastReviewDate)
                .HasColumnType("datetime2");

            builder.Property(x => x.NextReviewDate)
                .HasColumnType("datetime2");

            builder.Property(x => x.Description)
                .HasColumnType("nvarchar(max)");

            builder.Property(x => x.SortOrder)
                .IsRequired()
                .HasDefaultValue(0);

            builder.Property(x => x.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            builder.Property(x => x.CreatedById)
                .HasColumnType("nvarchar(450)");

            builder.Property(x => x.CreatedAt)
                .IsRequired()
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedById)
                .HasColumnType("nvarchar(450)");

            builder.Property(x => x.UpdatedAt)
                .IsRequired(false);

            builder.Property(x => x.DeletedById)
                .HasColumnType("nvarchar(450)");

            builder.Property(x => x.DeletedAt)
                .IsRequired(false);

            builder.HasOne(x => x.Category)
                .WithMany(x => x.Documents)
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.NoAction)
                .IsRequired();

            builder.HasOne(x => x.ParentDocument)
                .WithMany(x => x.ChildForms)
                .HasForeignKey(x => x.ParentDocumentId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(x => x.OwnerDepartment)
                .WithMany()
                .HasForeignKey(x => x.OwnerDepartmentId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(x => x.OwnerEmployee)
                .WithMany()
                .HasForeignKey(x => x.OwnerEmployeeId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(x => x.CurrentVersion)
                .WithMany()
                .HasForeignKey(x => x.CurrentVersionId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasIndex(x => x.DocumentCode)
                .IsUnique()
                .HasDatabaseName("UX_IsoDocumentMaster_DocumentCode");

            builder.HasIndex(x => new { x.DocumentType, x.Status, x.IsActive })
                .HasDatabaseName("IX_IsoDocumentMaster_Type_Status_IsActive");

            builder.HasIndex(x => new { x.CategoryId, x.SortOrder, x.DocumentCode })
                .HasDatabaseName("IX_IsoDocumentMaster_Category_Sort_Code");

            builder.HasIndex(x => new { x.ProcessCode, x.FormNo })
                .HasDatabaseName("IX_IsoDocumentMaster_Process_FormNo");

            builder.HasIndex(x => new { x.ParentDocumentId, x.IsForm, x.IsActive, x.SortOrder })
                .HasDatabaseName("IX_IsoDocumentMaster_ParentDocument_Form_Active_Sort");

            builder.HasIndex(x => x.NextReviewDate)
                .HasDatabaseName("IX_IsoDocumentMaster_NextReviewDate");
        }
    }
}
