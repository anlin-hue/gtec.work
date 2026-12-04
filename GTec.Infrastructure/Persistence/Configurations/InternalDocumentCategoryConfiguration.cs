using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class InternalDocumentCategoryConfiguration : IEntityTypeConfiguration<InternalDocumentCategory>
    {
        public void Configure(EntityTypeBuilder<InternalDocumentCategory> builder)
        {
            builder.ToTable("InternalDocumentCategory", "doc");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.DocumentType).HasMaxLength(30).IsRequired();
            builder.Property(x => x.CategoryCode).HasMaxLength(50).IsRequired();
            builder.Property(x => x.CategoryName).HasMaxLength(200).IsRequired();
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.DeletedById).HasMaxLength(450);
            builder.HasOne(x => x.ParentCategory).WithMany(x => x.ChildCategories).HasForeignKey(x => x.ParentCategoryId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(x => new { x.DocumentType, x.CategoryCode }).IsUnique().HasFilter("[DeletedAt] IS NULL");
            builder.HasIndex(x => new { x.DocumentType, x.IsActive, x.SortOrder });
            builder.HasIndex(x => new { x.ParentCategoryId, x.SortOrder });
        }
    }
}
