using System;

namespace GTec.Application.Common.Models
{
    public class UserAccessLogCreateDto
    {
        public string? UserId { get; set; }
        public string? UserName { get; set; }
        public string? Email { get; set; }
        public string Action { get; set; } = null!;
        public string? Provider { get; set; }
        public bool Succeeded { get; set; }
        public string? FailureReason { get; set; }
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
        public DateTime? OccurredAtUtc { get; set; }
        public string? Remark { get; set; }
    }
}
