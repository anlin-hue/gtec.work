using System;

namespace GTec.Domain.Entities;

public sealed class AttachmentExternalShare
{
    public long Id { get; set; }
    public int FileMasterId { get; set; }
    public string TokenHash { get; set; } = null!;
    public string CreatedByUserId { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsEnabled { get; set; } = true;
    public int? MaxAccessCount { get; set; }
    public int AccessCount { get; set; }
    public DateTime? LastAccessedAt { get; set; }
    public string? LastAccessIpAddress { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? RevokedByUserId { get; set; }

    public FileMaster FileMaster { get; set; } = null!;
}
