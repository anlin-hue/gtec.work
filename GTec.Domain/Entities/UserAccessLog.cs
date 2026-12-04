using System;

namespace GTec.Domain.Entities
{
    public class UserAccessLog
    {
        public int Id { get; set; }
        public string? UserId { get; set; }
        public string? UserName { get; set; }
        public string? Email { get; set; }
        public string Action { get; set; } = null!;
        public string? Provider { get; set; }
        public bool Succeeded { get; set; }
        public string? FailureReason { get; set; }
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
        public DateTime OccurredAt { get; set; }
        public string? Remark { get; set; }
    }
}
