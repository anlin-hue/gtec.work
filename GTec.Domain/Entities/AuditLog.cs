using System;

namespace GTec.Domain.Entities
{
    public class AuditLog
    {
        public int Id { get; set; }
        public string Action { get; set; } = null!;
        public string TargetType { get; set; } = null!;
        public string? TargetId { get; set; }
        public string? TargetCode { get; set; }
        public string? TargetName { get; set; }
        public string? ActorUserId { get; set; }
        public string? ActorUserName { get; set; }
        public DateTime OccurredAt { get; set; }
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
        public string? Summary { get; set; }
        public string? OldValuesJson { get; set; }
        public string? NewValuesJson { get; set; }
        public string? ChangedFieldsJson { get; set; }
        public string? DataJson { get; set; }
        public string? Remark { get; set; }
    }
}
