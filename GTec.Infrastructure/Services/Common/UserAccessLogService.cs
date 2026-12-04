using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;

namespace GTec.Infrastructure.Services.Common
{
    public class UserAccessLogService : IUserAccessLogService
    {
        private const int MaxUserIdLength = 450;
        private const int MaxUserNameLength = 256;
        private const int MaxEmailLength = 256;
        private const int MaxActionLength = 50;
        private const int MaxProviderLength = 50;
        private const int MaxFailureReasonLength = 500;
        private const int MaxIpAddressLength = 64;
        private const int MaxUserAgentLength = 500;
        private const int MaxRemarkLength = 500;

        private readonly ApplicationDbContext _db;

        public UserAccessLogService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task AddAsync(
            UserAccessLogCreateDto input,
            CancellationToken cancellationToken = default)
        {
            await AddPendingAsync(input, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public Task AddPendingAsync(
            UserAccessLogCreateDto input,
            CancellationToken cancellationToken = default)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            var entity = new UserAccessLog
            {
                UserId = NormalizeOptional(input.UserId, MaxUserIdLength),
                UserName = NormalizeOptional(input.UserName, MaxUserNameLength),
                Email = NormalizeOptional(input.Email, MaxEmailLength),
                Action = NormalizeRequired(input.Action, nameof(input.Action), MaxActionLength),
                Provider = NormalizeOptional(input.Provider, MaxProviderLength),
                Succeeded = input.Succeeded,
                FailureReason = NormalizeOptional(input.FailureReason, MaxFailureReasonLength),
                IpAddress = NormalizeOptional(input.IpAddress, MaxIpAddressLength),
                UserAgent = NormalizeOptional(input.UserAgent, MaxUserAgentLength),
                OccurredAt = input.OccurredAtUtc ?? DateTime.UtcNow,
                Remark = NormalizeOptional(input.Remark, MaxRemarkLength)
            };

            _db.UserAccessLogs.Add(entity);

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
                throw new ArgumentException($"{propertyName} 長度不可超過 {maxLength} 個字元。", propertyName);
            }

            return normalized;
        }

        private static string? NormalizeOptional(string? value, int maxLength)
        {
            var normalized = value?.Trim();

            if (string.IsNullOrWhiteSpace(normalized))
            {
                return null;
            }

            return normalized.Length <= maxLength
                ? normalized
                : normalized.Substring(0, maxLength);
        }
    }
}
