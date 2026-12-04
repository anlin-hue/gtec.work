using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using System.Text.RegularExpressions;

namespace GTec.Infrastructure.Services.Common
{
    public class ErrorLogService : IErrorLogService
    {
        private const int MaxSourceLength = 200;
        private const int MaxErrorTypeLength = 300;
        private const int MaxMessageLength = 1000;
        private const int MaxInnerMessageLength = 1000;
        private const int MaxRequestPathLength = 500;
        private const int MaxHttpMethodLength = 20;
        private const int MaxQueryStringLength = 1000;
        private const int MaxUserIdLength = 450;
        private const int MaxUserNameLength = 100;
        private const int MaxIpAddressLength = 64;
        private const int MaxUserAgentLength = 500;
        private const int MaxTraceIdLength = 100;
        private const int MaxRemarkLength = 500;
        private static readonly Regex[] SensitivePatterns =
        {
            new(@"(?i)(bearer\s+)[A-Za-z0-9._\-+/=]+", RegexOptions.Compiled),
            new(@"(?i)(password|pwd|access_token|refresh_token|id_token|token|client_secret|api[_-]?key|secret|authorization|cookie|accountkey)\s*[:=]\s*([^;,\s]+)", RegexOptions.Compiled),
            new(@"(?i)(connection\s*string\s*[:=]).+", RegexOptions.Compiled)
        };

        private readonly ApplicationDbContext _db;

        public ErrorLogService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task AddAsync(
            ErrorLogCreateDto input,
            CancellationToken cancellationToken = default)
        {
            await AddPendingAsync(input, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public Task AddPendingAsync(
            ErrorLogCreateDto input,
            CancellationToken cancellationToken = default)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            var exception = input.Exception;
            var errorType = input.ErrorType ?? exception?.GetType().FullName ?? "Error";
            var message = input.Message ?? exception?.Message;

            if (string.IsNullOrWhiteSpace(message))
            {
                throw new ArgumentException("Message 或 Exception 至少需提供一項。", nameof(input));
            }

            var entity = new ErrorLog
            {
                Source = NormalizeOptional(input.Source, MaxSourceLength),
                ErrorType = NormalizeRequired(errorType, nameof(input.ErrorType), MaxErrorTypeLength),
                Message = NormalizeRequired(Sanitize(message), nameof(input.Message), MaxMessageLength),
                StackTrace = NormalizeOptional(Sanitize(exception?.ToString())),
                InnerMessage = NormalizeOptional(Sanitize(exception?.InnerException?.Message), MaxInnerMessageLength),
                RequestPath = NormalizeOptional(input.RequestPath, MaxRequestPathLength),
                HttpMethod = NormalizeOptional(input.HttpMethod, MaxHttpMethodLength),
                QueryString = NormalizeOptional(input.QueryString, MaxQueryStringLength),
                UserId = NormalizeOptional(input.UserId, MaxUserIdLength),
                UserName = NormalizeOptional(input.UserName, MaxUserNameLength),
                IpAddress = NormalizeOptional(input.IpAddress, MaxIpAddressLength),
                UserAgent = NormalizeOptional(input.UserAgent, MaxUserAgentLength),
                TraceId = NormalizeOptional(input.TraceId, MaxTraceIdLength),
                DataJson = NormalizeOptional(Sanitize(input.DataJson)),
                Handled = input.Handled,
                OccurredAt = input.OccurredAtUtc ?? DateTime.UtcNow,
                Remark = NormalizeOptional(input.Remark, MaxRemarkLength)
            };

            _db.ErrorLogs.Add(entity);

            return Task.CompletedTask;
        }

        private static string NormalizeRequired(
            string? value,
            string propertyName,
            int maxLength)
        {
            var normalized = value?.Trim();

            if (string.IsNullOrWhiteSpace(normalized))
            {
                throw new ArgumentException($"{propertyName} 不可空白。", propertyName);
            }

            if (normalized.Length > maxLength)
            {
                return normalized.Substring(0, maxLength);
            }

            return normalized;
        }

        private static string? NormalizeOptional(string? value, int? maxLength = null)
        {
            var normalized = value?.Trim();

            if (string.IsNullOrWhiteSpace(normalized))
            {
                return null;
            }

            return maxLength.HasValue && normalized.Length > maxLength.Value
                ? normalized.Substring(0, maxLength.Value)
                : normalized;
        }

        private static string? Sanitize(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return value;
            }

            var sanitized = value;
            foreach (var pattern in SensitivePatterns)
            {
                sanitized = pattern.Replace(sanitized, match =>
                    match.Groups.Count > 1
                        ? $"{match.Groups[1].Value}=[REDACTED]"
                        : "[REDACTED]");
            }

            return sanitized;
        }
    }
}
