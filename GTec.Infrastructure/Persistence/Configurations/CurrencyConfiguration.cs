using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class CurrencyConfiguration : IEntityTypeConfiguration<Currency>
    {
        public void Configure(EntityTypeBuilder<Currency> builder)
        {
            builder.ToTable("Currency", "cmn", tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("CK_Currency_CurrencyCode_Format", "LEN([CurrencyCode]) = 3 AND [CurrencyCode] NOT LIKE '%[^A-Z]%'");
                tableBuilder.HasCheckConstraint("CK_Currency_DecimalPlaces_Range", "[DecimalPlaces] >= 0 AND [DecimalPlaces] <= 6");
                tableBuilder.HasCheckConstraint("CK_Currency_SortOrder_Range", "[SortOrder] >= 0 AND [SortOrder] <= 9999");
            });

            builder.HasKey(x => x.Id);

            builder.Property(x => x.CurrencyCode)
                .IsRequired()
                .HasMaxLength(3)
                .IsUnicode(false);

            builder.Property(x => x.CurrencyName)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(x => x.CurrencyNameEn)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.Symbol)
                .IsRequired()
                .HasMaxLength(10);

            builder.Property(x => x.DecimalPlaces)
                .HasDefaultValue(2);

            builder.Property(x => x.IsBaseCurrency)
                .HasDefaultValue(false);

            builder.Property(x => x.SortOrder)
                .HasDefaultValue(0);

            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            builder.Property(x => x.CreatedAt)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => x.CurrencyCode)
                .IsUnique();

            builder.HasData(
                new Currency
                {
                    Id = 1,
                    CurrencyCode = "TWD",
                    CurrencyName = "新台幣",
                    CurrencyNameEn = "Taiwan Dollar",
                    Symbol = "NT$",
                    DecimalPlaces = 0,
                    IsBaseCurrency = true,
                    SortOrder = 10,
                    IsActive = true,
                    CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                },
                new Currency
                {
                    Id = 2,
                    CurrencyCode = "USD",
                    CurrencyName = "美元",
                    CurrencyNameEn = "US Dollar",
                    Symbol = "$",
                    DecimalPlaces = 2,
                    IsBaseCurrency = false,
                    SortOrder = 20,
                    IsActive = true,
                    CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                },
                new Currency
                {
                    Id = 3,
                    CurrencyCode = "EUR",
                    CurrencyName = "歐元",
                    CurrencyNameEn = "Euro",
                    Symbol = "€",
                    DecimalPlaces = 2,
                    IsBaseCurrency = false,
                    SortOrder = 30,
                    IsActive = true,
                    CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                },
                new Currency
                {
                    Id = 4,
                    CurrencyCode = "CNY",
                    CurrencyName = "人民幣",
                    CurrencyNameEn = "Chinese Yuan",
                    Symbol = "¥",
                    DecimalPlaces = 2,
                    IsBaseCurrency = false,
                    SortOrder = 40,
                    IsActive = true,
                    CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                }
            );
        }
    }
}
