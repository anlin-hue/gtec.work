
using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class NumberingSequenceConfiguration : IEntityTypeConfiguration<NumberingSequence>
    {
        public void Configure(EntityTypeBuilder<NumberingSequence> builder)
        {
            builder.ToTable("NumberingSequence", "com");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.DocType)
                   .IsRequired()
                   .HasMaxLength(20);

            builder.Property(x => x.Prefix)
                   .HasMaxLength(20);

            builder.Property(x => x.Year)
                   .IsRequired();

            builder.Property(x => x.CurrentNo)
                   .IsRequired();

            builder.Property(x => x.Padding)
                   .HasDefaultValue(4);

            builder.Property(x => x.IsActive)
                   .HasDefaultValue(true);

            builder.Property(x => x.CreatedAt)
                   .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedAt)
                   .IsRequired(false);

            builder.HasIndex(x => new { x.DocType, x.Year }).IsUnique();
        }
    }
}
