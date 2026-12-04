namespace GTec.Domain.Entities;

public sealed class PwaNotification
{
    public long Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string NotificationType { get; set; } = "General";
    public string? TargetUrl { get; set; }
    public string AudienceType { get; set; } = "All";
    public string? AudienceValue { get; set; }
    public bool SendInApp { get; set; } = true;
    public bool SendPush { get; set; } = true;
    public string Status { get; set; } = "Draft";
    public DateTime? ScheduledAt { get; set; }
    public DateTime? SentAt { get; set; }
    public string? CreatedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public ICollection<PwaNotificationRecipient> Recipients { get; set; } = new List<PwaNotificationRecipient>();
}

public sealed class PwaNotificationRecipient
{
    public long Id { get; set; }
    public long NotificationId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public bool IsHidden { get; set; }
    public DateTime? HiddenAt { get; set; }
    public bool IsClicked { get; set; }
    public DateTime? ClickedAt { get; set; }
    public string PushStatus { get; set; } = "Pending";
    public DateTime? PushSentAt { get; set; }
    public string? PushError { get; set; }
    public PwaNotification Notification { get; set; } = null!;
}

public sealed class PwaPushSubscription
{
    public long Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Endpoint { get; set; } = string.Empty;
    public string P256dh { get; set; } = string.Empty;
    public string Auth { get; set; } = string.Empty;
    public string? DeviceName { get; set; }
    public string? UserAgent { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public DateTime? DisabledAt { get; set; }
}

public sealed class PwaWebPushKey
{
    public int Id { get; set; } = 1;
    public string Subject { get; set; } = "mailto:it@gtecsi.com.tw";
    public string PublicKey { get; set; } = string.Empty;
    public string ProtectedPrivateKey { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
