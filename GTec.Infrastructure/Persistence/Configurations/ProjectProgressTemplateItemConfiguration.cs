using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectProgressTemplateItemConfiguration : IEntityTypeConfiguration<ProjectProgressTemplateItem>
    {
        public void Configure(EntityTypeBuilder<ProjectProgressTemplateItem> builder)
        {
            builder.ToTable("ProjectProgressTemplateItem", "prj");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .HasColumnType("int")
                .ValueGeneratedOnAdd();

            builder.Property(x => x.TemplateId)
                .HasColumnType("int")
                .IsRequired();

            builder.Property(x => x.ProgressTypeCode)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(x => x.Title)
                .IsRequired()
                .HasMaxLength(200);

            builder.Property(x => x.Description)
                .HasMaxLength(1000);

            builder.Property(x => x.WeightPercent)
                .HasPrecision(5, 2)
                .HasDefaultValue(0m);

            builder.Property(x => x.SortOrder)
                .HasColumnType("int")
                .HasDefaultValue(0);

            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            builder.Property(x => x.CreatedById)
                .HasColumnType("int");

            builder.Property(x => x.CreatedAt)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedById)
                .HasColumnType("int");

            builder.Property(x => x.DeletedById)
                .HasColumnType("int");

            builder.HasIndex(x => new { x.TemplateId, x.SortOrder, x.Id })
                .HasDatabaseName("IX_ProjectProgressTemplateItem_TemplateId_SortOrder_Id");

            builder.HasIndex(x => new { x.TemplateId, x.ProgressTypeCode })
                .HasDatabaseName("IX_ProjectProgressTemplateItem_Template_Type");

            builder.HasOne<ProjectProgressTemplate>()
                .WithMany()
                .HasForeignKey(x => x.TemplateId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
