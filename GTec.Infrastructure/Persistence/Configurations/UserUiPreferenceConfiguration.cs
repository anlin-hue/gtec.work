using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public sealed class UserUiPreferenceConfiguration : IEntityTypeConfiguration<UserUiPreference>
{
    public void Configure(EntityTypeBuilder<UserUiPreference> builder)
    {
        builder.ToTable("UserUiPreference", "pwa", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint("CK_UserUiPreference_Scope_NotEmpty", "LEN(LTRIM(RTRIM([Scope]))) > 0");
            tableBuilder.HasCheckConstraint("CK_UserUiPreference_PreferenceKey_NotEmpty", "LEN(LTRIM(RTRIM([PreferenceKey]))) > 0");
            tableBuilder.HasCheckConstraint("CK_UserUiPreference_ValueType", "[ValueType] IN (N'String', N'Int', N'Decimal', N'Bool', N'Json')");
            tableBuilder.HasCheckConstraint("CK_UserUiPreference_SchemaVersion", "[SchemaVersion] >= 1");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.UserId).IsRequired().HasMaxLength(450);
        builder.Property(x => x.Scope).IsRequired().HasMaxLength(50);
        builder.Property(x => x.PreferenceKey).IsRequired().HasMaxLength(100);
        builder.Property(x => x.ValueType).IsRequired().HasMaxLength(20).HasDefaultValue("Json");
        builder.Property(x => x.PreferenceValue).HasColumnType("nvarchar(max)");
        builder.Property(x => x.SchemaVersion).HasDefaultValue(1);
        builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasIndex(x => new { x.UserId, x.Scope, x.PreferenceKey }).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.Scope });
    }
}
