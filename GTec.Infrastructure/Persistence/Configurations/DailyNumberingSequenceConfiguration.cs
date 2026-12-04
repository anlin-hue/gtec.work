using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class DailyNumberingSequenceConfiguration : IEntityTypeConfiguration<DailyNumberingSequence>
    {
        public void Configure(EntityTypeBuilder<DailyNumberingSequence> builder)
        {
            builder.ToTable("DailyNumberingSequence", "com");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.DocType).IsRequired().HasMaxLength(20);
            builder.Property(x => x.SequenceDate).HasColumnType("date").IsRequired();
            builder.Property(x => x.CurrentNo).IsRequired();
            builder.Property(x => x.Padding).HasDefaultValue(3);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.HasIndex(x => new { x.DocType, x.SequenceDate }).IsUnique();
        }
    }
}
