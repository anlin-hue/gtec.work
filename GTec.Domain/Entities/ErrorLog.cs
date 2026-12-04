using System;

namespace GTec.Domain.Entities
{
    public class ErrorLog
    {
        public int Id { get; set; }
        public string? Source { get; set; }
        public string ErrorType { get; set; } = null!;
        public string Message { get; set; } = null!;
        public string? StackTrace { get; set; }
        public string? InnerMessage { get; set; }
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
        public DateTime OccurredAt { get; set; }
        public string? Remark { get; set; }
    }
}
