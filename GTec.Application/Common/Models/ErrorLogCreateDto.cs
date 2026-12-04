using System;

namespace GTec.Application.Common.Models
{
    public class ErrorLogCreateDto
    {
        public string? Source { get; set; }
        public string? ErrorType { get; set; }
        public string? Message { get; set; }
        public Exception? Exception { get; set; }
        public string? RequestPath { get; set; }
        public string? HttpMethod { get; set; }
        public string? QueryString { get; set; }
        public string? UserId { get; set; }
        public string? UserName { get; set; }
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
        public string? TraceId { get; set; }
        public string? DataJson { get; set; }
        public bool Handled { get; set; }
        public DateTime? OccurredAtUtc { get; set; }
        public string? Remark { get; set; }
    }
}
