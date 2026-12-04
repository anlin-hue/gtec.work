using GTec.Application.GeneralAssets;
using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class AssetLoanConfiguration : IEntityTypeConfiguration<AssetLoan>
    {
        public void Configure(EntityTypeBuilder<AssetLoan> builder)
        {
            builder.ToTable("AssetLoan", "asset");

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.StatusCode).IsRequired().HasMaxLength(30);
            builder.Property(x => x.LoanDate).HasColumnType("date");
            builder.Property(x => x.ExpectedReturnDate).HasColumnType("date");
            builder.Property(x => x.ReturnedDate).HasColumnType("date");
            builder.Property(x => x.Purpose).IsRequired().HasMaxLength(1000);
            builder.Property(x => x.LoanRemarks).HasMaxLength(1000);
            builder.Property(x => x.ReturnCondition).HasMaxLength(1000);
            builder.Property(x => x.ReturnRemarks).HasMaxLength(1000);
            builder.Property(x => x.LoanedAt).HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => new { x.AssetId, x.LoanDate, x.Id })
                .HasDatabaseName("IX_AssetLoan_Asset_LoanDate");

            builder.HasIndex(x => new { x.StatusCode, x.ExpectedReturnDate })
                .HasDatabaseName("IX_AssetLoan_Status_ExpectedReturnDate");

            builder.HasIndex(x => new { x.BorrowerEmployeeId, x.StatusCode, x.ExpectedReturnDate })
                .HasDatabaseName("IX_AssetLoan_Borrower_Status_ExpectedReturnDate");

            builder.HasIndex(x => x.AssetId)
                .HasDatabaseName("UX_AssetLoan_Asset_Open")
                .IsUnique()
                .HasFilter($"[StatusCode] = N'{AssetLoanStatusCodes.Borrowed}'");

            builder.HasOne(x => x.Asset)
                .WithMany()
                .HasForeignKey(x => x.AssetId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.BorrowerEmployee)
                .WithMany()
                .HasForeignKey(x => x.BorrowerEmployeeId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.LoanMovement)
                .WithMany()
                .HasForeignKey(x => x.LoanMovementId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.ReturnMovement)
                .WithMany()
                .HasForeignKey(x => x.ReturnMovementId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
