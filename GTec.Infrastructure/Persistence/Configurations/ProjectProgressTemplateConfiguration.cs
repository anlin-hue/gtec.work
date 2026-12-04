using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectProgressTemplateConfiguration : IEntityTypeConfiguration<ProjectProgressTemplate>
    {
        public void Configure(EntityTypeBuilder<ProjectProgressTemplate> builder)
        {
            builder.ToTable("ProjectProgressTemplate", "prj");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .HasColumnType("int")
                .ValueGeneratedOnAdd();

            builder.Property(x => x.TemplateCode)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(x => x.TemplateName)
                .IsRequired()
                .HasMaxLength(200);

            builder.Property(x => x.Description)
                .HasMaxLength(1000);

            builder.Property(x => x.IsDefault)
                .HasDefaultValue(false);

            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            builder.Property(x => x.SortOrder)
                .HasColumnType("int")
                .HasDefaultValue(0);

            builder.Property(x => x.CreatedById)
                .HasColumnType("int");

            builder.Property(x => x.CreatedAt)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedById)
                .HasColumnType("int");

            builder.Property(x => x.DeletedById)
                .HasColumnType("int");

            builder.HasIndex(x => x.TemplateCode)
                .IsUnique()
                .HasFilter("[DeletedAt] IS NULL")
                .HasDatabaseName("UX_ProjectProgressTemplate_TemplateCode");

            builder.HasIndex(x => new { x.IsActive, x.SortOrder, x.Id })
                .HasDatabaseName("IX_ProjectProgressTemplate_IsActive_SortOrder_Id");
        }
    }
}
