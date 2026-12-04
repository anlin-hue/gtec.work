using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectBidConversionConfiguration : IEntityTypeConfiguration<ProjectBidConversion>
    {
        public void Configure(EntityTypeBuilder<ProjectBidConversion> builder)
        {
            builder.ToTable("ProjectBidConversion", "prj");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.BidProjectNo).IsRequired().HasColumnType("nvarchar(6)");
            builder.Property(x => x.FormalProjectNo).IsRequired().HasColumnType("nvarchar(6)");
            builder.Property(x => x.ConvertedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.ConvertedById).HasColumnType("bigint");
            builder.Property(x => x.ConversionNote).HasMaxLength(1000);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.CreatedById).HasColumnType("bigint");
            builder.Property(x => x.UpdatedById).HasColumnType("bigint");

            builder.HasIndex(x => x.BidProjectId)
                .IsUnique()
                .HasFilter("[IsActive] = 1");

            builder.HasIndex(x => x.FormalProjectId)
                .IsUnique()
                .HasFilter("[IsActive] = 1");

            builder.HasIndex(x => new { x.BidProjectNo, x.FormalProjectNo });

            builder.HasOne(x => x.BidProject)
                .WithMany()
                .HasForeignKey(x => x.BidProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.FormalProject)
                .WithMany()
                .HasForeignKey(x => x.FormalProjectId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
