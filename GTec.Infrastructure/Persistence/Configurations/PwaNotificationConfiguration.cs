using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public sealed class PwaNotificationConfiguration : IEntityTypeConfiguration<PwaNotification>
{
    public void Configure(EntityTypeBuilder<PwaNotification> b)
    {
        b.ToTable("Notification", "pwa"); b.HasKey(x => x.Id);
        b.Property(x => x.Title).IsRequired().HasMaxLength(200);
        b.Property(x => x.Body).IsRequired().HasMaxLength(1000);
        b.Property(x => x.NotificationType).IsRequired().HasMaxLength(50);
        b.Property(x => x.TargetUrl).HasMaxLength(1000);
        b.Property(x => x.AudienceType).IsRequired().HasMaxLength(30);
        b.Property(x => x.AudienceValue).HasColumnType("nvarchar(max)");
        b.Property(x => x.Status).IsRequired().HasMaxLength(30);
        b.Property(x => x.CreatedById).HasMaxLength(450);
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => new { x.Status, x.CreatedAt });
    }
}
public sealed class PwaNotificationRecipientConfiguration : IEntityTypeConfiguration<PwaNotificationRecipient>
{
    public void Configure(EntityTypeBuilder<PwaNotificationRecipient> b)
    {
        b.ToTable("NotificationRecipient", "pwa"); b.HasKey(x => x.Id);
        b.Property(x => x.UserId).IsRequired().HasMaxLength(450);
        b.Property(x => x.PushStatus).IsRequired().HasMaxLength(30);
        b.Property(x => x.PushError).HasMaxLength(1000);
        b.HasOne(x => x.Notification).WithMany(x => x.Recipients).HasForeignKey(x => x.NotificationId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.UserId, x.IsHidden, x.IsRead, x.NotificationId });
        b.HasIndex(x => new { x.NotificationId, x.UserId }).IsUnique();
    }
}
public sealed class PwaPushSubscriptionConfiguration : IEntityTypeConfiguration<PwaPushSubscription>
{
    public void Configure(EntityTypeBuilder<PwaPushSubscription> b)
    {
        b.ToTable("PushSubscription", "pwa"); b.HasKey(x => x.Id);
        b.Property(x => x.UserId).IsRequired().HasMaxLength(450);
        b.Property(x => x.Endpoint).IsRequired().HasMaxLength(2000);
        b.Property(x => x.P256dh).IsRequired().HasMaxLength(500);
        b.Property(x => x.Auth).IsRequired().HasMaxLength(500);
        b.Property(x => x.DeviceName).HasMaxLength(200);
        b.Property(x => x.UserAgent).HasMaxLength(1000);
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => new { x.UserId, x.IsActive });
        b.HasIndex(x => x.Endpoint).IsUnique();
    }
}
public sealed class PwaWebPushKeyConfiguration : IEntityTypeConfiguration<PwaWebPushKey>
{
    public void Configure(EntityTypeBuilder<PwaWebPushKey> b)
    {
        b.ToTable("WebPushKey", "pwa"); b.HasKey(x => x.Id);
        b.Property(x => x.Subject).IsRequired().HasMaxLength(500);
        b.Property(x => x.PublicKey).IsRequired().HasMaxLength(500);
        b.Property(x => x.ProtectedPrivateKey).IsRequired().HasMaxLength(2000);
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
    }
}
