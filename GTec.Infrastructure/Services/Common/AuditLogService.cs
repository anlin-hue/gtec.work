using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Common
{
    public class AuditLogService : IAuditLogService
    {
        private const int MaxActionLength = 50;
        private const int MaxTargetTypeLength = 100;
        private const int MaxTargetIdLength = 100;
        private const int MaxTargetCodeLength = 100;
        private const int MaxTargetNameLength = 300;
        private const int MaxActorUserIdLength = 450;
        private const int MaxActorUserNameLength = 100;
        private const int MaxIpAddressLength = 64;
        private const int MaxUserAgentLength = 500;
        private const int MaxSummaryLength = 500;
        private const int MaxRemarkLength = 500;

        private readonly ApplicationDbContext _db;

        public AuditLogService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task AddAsync(
            AuditLogCreateDto input,
            CancellationToken cancellationToken = default)
        {
            await AddPendingAsync(input, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task AddPendingAsync(
            AuditLogCreateDto input,
            CancellationToken cancellationToken = default)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            var actorUserId = NormalizeOptional(input.ActorUserId, MaxActorUserIdLength);
            var actorUserName = NormalizeOptional(input.ActorUserName, MaxActorUserNameLength);

            if (string.IsNullOrWhiteSpace(actorUserName))
            {
                actorUserName = await ResolveUserNameAsync(actorUserId, cancellationToken);
            }

            var entity = new AuditLog
            {
                Action = NormalizeRequired(input.Action, nameof(input.Action), MaxActionLength),
                TargetType = NormalizeRequired(input.TargetType, nameof(input.TargetType), MaxTargetTypeLength),
                TargetId = NormalizeOptional(input.TargetId, MaxTargetIdLength),
                TargetCode = NormalizeOptional(input.TargetCode, MaxTargetCodeLength),
                TargetName = NormalizeOptional(input.TargetName, MaxTargetNameLength),
                ActorUserId = actorUserId,
                ActorUserName = actorUserName,
                OccurredAt = input.OccurredAtUtc ?? DateTime.UtcNow,
                IpAddress = NormalizeOptional(input.IpAddress, MaxIpAddressLength),
                UserAgent = NormalizeOptional(input.UserAgent, MaxUserAgentLength),
                Summary = NormalizeOptional(input.Summary, MaxSummaryLength),
                OldValuesJson = NormalizeOptional(input.OldValuesJson),
                NewValuesJson = NormalizeOptional(input.NewValuesJson),
                ChangedFieldsJson = NormalizeOptional(input.ChangedFieldsJson),
                DataJson = NormalizeOptional(input.DataJson),
                Remark = NormalizeOptional(input.Remark, MaxRemarkLength)
            };

            _db.AuditLogs.Add(entity);
        }

        private async Task<string?> ResolveUserNameAsync(
            string? userId,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            var displayName = await (
                from profile in _db.UserProfiles.AsNoTracking()
                join employee in _db.Employees.AsNoTracking()
                    on profile.EmployeeId equals employee.Id into employeeJoin
                from employee in employeeJoin.DefaultIfEmpty()
                where profile.UserId == userId && profile.IsActive
                select profile.DisplayNameOverride ?? (employee != null ? employee.DisplayName : null)
            ).FirstOrDefaultAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(displayName))
            {
                return NormalizeOptional(displayName, MaxActorUserNameLength);
            }

            var identityName = await _db.Users
                .AsNoTracking()
                .Where(x => x.Id == userId)
                .Select(x => x.UserName ?? x.Email ?? x.Id)
                .FirstOrDefaultAsync(cancellationToken);

            return NormalizeOptional(identityName ?? userId, MaxActorUserNameLength);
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
    }
}
