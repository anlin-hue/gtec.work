using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class IsoDocumentCategoryConfiguration : IEntityTypeConfiguration<IsoDocumentCategory>
    {
        public void Configure(EntityTypeBuilder<IsoDocumentCategory> builder)
        {
            builder.ToTable("DocumentCategory", "iso");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .ValueGeneratedOnAdd();

            builder.Property(x => x.CategoryCode)
                .IsRequired()
                .HasColumnType("nvarchar(30)");

            builder.Property(x => x.CategoryName)
                .IsRequired()
                .HasColumnType("nvarchar(100)");

            builder.Property(x => x.CategoryNameEn)
                .HasColumnType("nvarchar(150)");

            builder.Property(x => x.CategoryLevel)
                .IsRequired()
                .HasDefaultValue(1);

            builder.Property(x => x.Description)
                .HasColumnType("nvarchar(500)");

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

            builder.HasOne(x => x.ParentCategory)
                .WithMany(x => x.ChildCategories)
                .HasForeignKey(x => x.ParentCategoryId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasIndex(x => x.CategoryCode)
                .IsUnique()
                .HasDatabaseName("UX_IsoDocumentCategory_CategoryCode");

            builder.HasIndex(x => new { x.ParentCategoryId, x.SortOrder, x.CategoryCode })
                .HasDatabaseName("IX_IsoDocumentCategory_Parent_Sort_Code");

            builder.HasIndex(x => new { x.CategoryLevel, x.IsActive })
                .HasDatabaseName("IX_IsoDocumentCategory_Level_IsActive");
        }
    }
}
