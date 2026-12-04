using System;
using System.Threading;
using System.Threading.Tasks;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Common
{
    public class StatusLogService : IStatusLogService
    {
        private const int MaxDocTypeLength = 20;
        private const int MaxStatusLength = 20;
        private const int MaxActionLength = 50;
        private const int MaxStepNameLength = 100;
        private const int MaxChangedByIdLength = 450;
        private const int MaxChangedByNameLength = 100;
        private const int MaxRemarkLength = 500;

        private readonly ApplicationDbContext _db;

        public StatusLogService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task AddAsync(
            StatusLogCreateDto input,
            CancellationToken cancellationToken = default)
        {
            await AddPendingAsync(input, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task AddPendingAsync(
            StatusLogCreateDto input,
            CancellationToken cancellationToken = default)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            var docType = NormalizeRequired(input.DocType, nameof(input.DocType), MaxDocTypeLength);
            var newStatus = NormalizeRequired(input.NewStatus, nameof(input.NewStatus), MaxStatusLength);
            var oldStatus = NormalizeOptional(input.OldStatus, MaxStatusLength) ?? string.Empty;

            var changedById = NormalizeOptional(input.ChangedById, MaxChangedByIdLength);
            var changedByName = NormalizeOptional(input.ChangedByName, MaxChangedByNameLength);

            if (string.IsNullOrWhiteSpace(changedByName))
            {
                changedByName = await ResolveChangedByNameAsync(changedById, cancellationToken);
            }

            var entity = new StatusLog
            {
                DocType = docType,
                DocId = input.DocId,
                OldStatus = oldStatus,
                NewStatus = newStatus,
                Action = NormalizeOptional(input.Action, MaxActionLength),
                StepName = NormalizeOptional(input.StepName, MaxStepNameLength),
                ChangedById = changedById,
                ChangedByName = changedByName,
                ChangedAt = input.ChangedAtUtc ?? DateTime.UtcNow,
                Remark = NormalizeOptional(input.Remark, MaxRemarkLength)
            };

            _db.StatusLogs.Add(entity);
        }

        private async Task<string?> ResolveChangedByNameAsync(
            string? changedById,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(changedById))
            {
                return null;
            }

            var displayName = await (
                from profile in _db.UserProfiles.AsNoTracking()
                join employee in _db.Employees.AsNoTracking()
                    on profile.EmployeeId equals employee.Id into employeeJoin
                from employee in employeeJoin.DefaultIfEmpty()
                where profile.UserId == changedById && profile.IsActive
                select profile.DisplayNameOverride ?? (employee != null ? employee.DisplayName : null)
            ).FirstOrDefaultAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(displayName))
            {
                return NormalizeOptional(displayName, MaxChangedByNameLength);
            }

            var identityName = await _db.Users
                .AsNoTracking()
                .Where(x => x.Id == changedById)
                .Select(x => x.UserName ?? x.Email ?? x.Id)
                .FirstOrDefaultAsync(cancellationToken);

            return NormalizeOptional(identityName ?? changedById, MaxChangedByNameLength);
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

        private static string? NormalizeOptional(
            string? value,
            int maxLength)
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
