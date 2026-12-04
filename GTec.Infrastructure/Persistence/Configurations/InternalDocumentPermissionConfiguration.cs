using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace GTec.Infrastructure.Persistence.Configurations
{
    public class InternalDocumentPermissionConfiguration : IEntityTypeConfiguration<InternalDocumentPermission>
    {
        public void Configure(EntityTypeBuilder<InternalDocumentPermission> builder)
        {
            builder.ToTable("InternalDocumentPermission", "doc");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.SubjectType).HasMaxLength(30).IsRequired();
            builder.Property(x => x.SubjectId).HasMaxLength(450).IsRequired();
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.DeletedById).HasMaxLength(450);
            builder.HasOne(x => x.Document).WithMany(x => x.Permissions).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
            builder.HasIndex(x => new { x.DocumentId, x.SubjectType, x.SubjectId }).IsUnique().HasFilter("[DeletedAt] IS NULL");
        }
    }
}
