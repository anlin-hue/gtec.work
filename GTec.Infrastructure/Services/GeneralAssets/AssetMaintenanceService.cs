using System.Data;
using GTec.Application.Common.Models;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.GeneralAssets
{
    public class AssetMaintenanceService : IAssetMaintenanceService
    {
        private static readonly HashSet<string> ValidStatusCodes = new(StringComparer.OrdinalIgnoreCase)
        {
            AssetMaintenanceStatusCodes.Requested,
            AssetMaintenanceStatusCodes.InProgress,
            AssetMaintenanceStatusCodes.Completed,
            AssetMaintenanceStatusCodes.Cancelled
        };

        private readonly ApplicationDbContext _db;
        private readonly IAssetMovementService _assetMovementService;

        public AssetMaintenanceService(
            ApplicationDbContext db,
            IAssetMovementService assetMovementService)
        {
            _db = db;
            _assetMovementService = assetMovementService;
        }

        public async Task<PagedResult<AssetMaintenanceListItemDto>> GetPagedListAsync(
            AssetMaintenanceListFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : Math.Min(filter.PageSize, 100);

            var query = _db.AssetMaintenances.AsNoTracking().AsQueryable();

            if (filter.AssetId.HasValue)
            {
                query = query.Where(x => x.AssetId == filter.AssetId.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.AssetDomainCode))
            {
                var domainCode = filter.AssetDomainCode.Trim().ToUpperInvariant();
                if (AssetDomainCodes.IsKnown(domainCode))
                {
                    filter.AssetDomainCode = domainCode;
                    query = query.Where(x => x.Asset!.AssetDomainCode == domainCode);
                }
            }

            if (!string.IsNullOrWhiteSpace(filter.StatusCode))
            {
                var statusCode = filter.StatusCode.Trim().ToUpperInvariant();
                if (ValidStatusCodes.Contains(statusCode))
                {
                    filter.StatusCode = statusCode;
                    query = query.Where(x => x.StatusCode == statusCode);
                }
            }

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    (x.Asset!.AssetNo != null && x.Asset.AssetNo.Contains(keyword)) ||
                    x.Asset.AssetName.Contains(keyword) ||
                    (x.Asset.ComputerName != null && x.Asset.ComputerName.Contains(keyword)) ||
                    x.FaultDescription.Contains(keyword) ||
                    (x.Vendor != null && x.Vendor.VendorName.Contains(keyword)));
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var items = await query
                .OrderByDescending(x => x.ReportedDate)
                .ThenByDescending(x => x.Id)
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new AssetMaintenanceListItemDto
                {
                    Id = x.Id,
                    AssetId = x.AssetId,
                    AssetDomainCode = x.Asset!.AssetDomainCode,
                    AssetNo = x.Asset.AssetNo ?? string.Empty,
                    AssetName = x.Asset.AssetName,
                    ComputerName = x.Asset.ComputerName,
                    StatusCode = x.StatusCode,
                    StatusName = x.StatusCode,
                    ReportedDate = x.ReportedDate,
                    StartedDate = x.StartedDate,
                    CompletedDate = x.CompletedDate,
                    FaultDescription = x.FaultDescription,
                    VendorName = x.Vendor != null ? x.Vendor.VendorName : null,
                    EstimatedCost = x.EstimatedCost,
                    ActualCost = x.ActualCost,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt
                })
                .ToListAsync(cancellationToken);

            await PopulateListDisplayValuesAsync(items, cancellationToken);

            return new PagedResult<AssetMaintenanceListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<IReadOnlyList<AssetMaintenanceListItemDto>> GetListByAssetIdAsync(
            int assetId,
            CancellationToken cancellationToken = default)
        {
            var items = await _db.AssetMaintenances.AsNoTracking()
                .Where(x => x.AssetId == assetId)
                .OrderByDescending(x => x.ReportedDate)
                .ThenByDescending(x => x.Id)
                .Select(x => new AssetMaintenanceListItemDto
                {
                    Id = x.Id,
                    AssetId = x.AssetId,
                    AssetDomainCode = x.Asset!.AssetDomainCode,
                    AssetNo = x.Asset.AssetNo ?? string.Empty,
                    AssetName = x.Asset.AssetName,
                    ComputerName = x.Asset.ComputerName,
                    StatusCode = x.StatusCode,
                    StatusName = x.StatusCode,
                    ReportedDate = x.ReportedDate,
                    StartedDate = x.StartedDate,
                    CompletedDate = x.CompletedDate,
                    FaultDescription = x.FaultDescription,
                    VendorName = x.Vendor != null ? x.Vendor.VendorName : null,
                    EstimatedCost = x.EstimatedCost,
                    ActualCost = x.ActualCost,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt
                })
                .ToListAsync(cancellationToken);

            await PopulateListDisplayValuesAsync(items, cancellationToken);
            return items;
        }

        public async Task<AssetMaintenanceDetailsDto?> GetDetailsAsync(int id, CancellationToken cancellationToken = default)
        {
            var item = await _db.AssetMaintenances.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new AssetMaintenanceDetailsDto
                {
                    Id = x.Id,
                    AssetId = x.AssetId,
                    AssetDomainCode = x.Asset!.AssetDomainCode,
                    AssetNo = x.Asset.AssetNo ?? string.Empty,
                    AssetName = x.Asset.AssetName,
                    ComputerName = x.Asset.ComputerName,
                    AssetStatusCode = x.Asset.AssetStatus!.Code,
                    AssetStatusName = x.Asset.AssetStatus.Name,
                    StatusCode = x.StatusCode,
                    StatusName = x.StatusCode,
                    ReportedDate = x.ReportedDate,
                    FaultDescription = x.FaultDescription,
                    VendorId = x.VendorId,
                    VendorName = x.Vendor != null ? x.Vendor.VendorName : null,
                    EstimatedCost = x.EstimatedCost,
                    ActualCost = x.ActualCost,
                    Remarks = x.Remarks,
                    StartedDate = x.StartedDate,
                    StartRemarks = x.StartRemarks,
                    CompletedDate = x.CompletedDate,
                    RepairDescription = x.RepairDescription,
                    CompletionResult = x.CompletionResult,
                    CompleteRemarks = x.CompleteRemarks,
                    CancelledDate = x.CancelledDate,
                    CancelReason = x.CancelReason,
                    StartMovementId = x.StartMovementId,
                    CompleteMovementId = x.CompleteMovementId,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt,
                    StartedBy = x.StartedBy,
                    StartedAt = x.StartedAt,
                    CompletedBy = x.CompletedBy,
                    CompletedAt = x.CompletedAt,
                    CancelledBy = x.CancelledBy,
                    CancelledAt = x.CancelledAt
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (item == null)
            {
                return null;
            }

            item.StatusName = AssetMaintenanceText.StatusName(item.StatusCode);
            await PopulateAuditNamesAsync(item, cancellationToken);
            return item;
        }

        public async Task<AssetMaintenanceCreateDto> GetForCreateAsync(int assetId, CancellationToken cancellationToken = default)
        {
            await EnsureAssetCanCreateMaintenanceAsync(assetId, cancellationToken);
            return new AssetMaintenanceCreateDto
            {
                AssetId = assetId,
                ReportedDate = DateTime.Today
            };
        }

        public async Task<AssetMaintenanceStartDto> GetForStartAsync(int id, CancellationToken cancellationToken = default)
        {
            var item = await _db.AssetMaintenances.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new { x.Id, x.StatusCode, x.ReportedDate, x.VendorId, x.EstimatedCost })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的維修單。");

            EnsureStatus(item.StatusCode, AssetMaintenanceStatusCodes.Requested, "只有待處理的維修單可以開始維修。");

            return new AssetMaintenanceStartDto
            {
                Id = item.Id,
                StartedDate = DateTime.Today < item.ReportedDate ? item.ReportedDate : DateTime.Today,
                VendorId = item.VendorId,
                EstimatedCost = item.EstimatedCost
            };
        }

        public async Task<AssetMaintenanceCompleteDto> GetForCompleteAsync(int id, CancellationToken cancellationToken = default)
        {
            var item = await _db.AssetMaintenances.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new { x.Id, x.StatusCode, x.StartedDate, x.EstimatedCost })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的維修單。");

            EnsureStatus(item.StatusCode, AssetMaintenanceStatusCodes.InProgress, "只有維修中的維修單可以完成。");

            var minimumDate = item.StartedDate ?? DateTime.Today;
            return new AssetMaintenanceCompleteDto
            {
                Id = item.Id,
                CompletedDate = DateTime.Today < minimumDate ? minimumDate : DateTime.Today,
                ActualCost = item.EstimatedCost
            };
        }

        public async Task<AssetMaintenanceCancelDto> GetForCancelAsync(int id, CancellationToken cancellationToken = default)
        {
            var item = await _db.AssetMaintenances.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new { x.Id, x.StatusCode, x.ReportedDate })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的維修單。");

            EnsureStatus(item.StatusCode, AssetMaintenanceStatusCodes.Requested, "只有尚未開始維修的維修單可以取消。");

            return new AssetMaintenanceCancelDto
            {
                Id = item.Id,
                CancelledDate = DateTime.Today < item.ReportedDate ? item.ReportedDate : DateTime.Today
            };
        }

        public async Task<IReadOnlyList<AssetLookupOptionDto>> GetVendorOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.Vendors.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.VendorName)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.VendorCode ?? string.Empty,
                    Name = x.VendorName,
                    SecondaryText = x.Phone
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<int> CreateAsync(
            AssetMaintenanceCreateDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var reportedDate = RequireWorkflowDate(model.ReportedDate, "請選擇報修日期。");
            EnsureNotFuture(reportedDate, "報修日期不可晚於今天。");
            EnsureNonNegative(model.EstimatedCost, "預估費用不可小於 0。");
            await ValidateVendorAsync(model.VendorId, cancellationToken);

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            await EnsureAssetCanCreateMaintenanceAsync(model.AssetId, cancellationToken);

            var maintenance = new AssetMaintenance
            {
                AssetId = model.AssetId,
                StatusCode = AssetMaintenanceStatusCodes.Requested,
                ReportedDate = reportedDate,
                FaultDescription = NormalizeRequired(model.FaultDescription, "請輸入故障描述。"),
                VendorId = model.VendorId,
                EstimatedCost = model.EstimatedCost,
                Remarks = NormalizeOptional(model.Remarks),
                CreatedBy = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.AssetMaintenances.Add(maintenance);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return maintenance.Id;
        }

        public async Task StartAsync(
            AssetMaintenanceStartDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var startedDate = RequireWorkflowDate(model.StartedDate, "請選擇送修日期。");
            EnsureNotFuture(startedDate, "送修日期不可晚於今天。");
            EnsureNonNegative(model.EstimatedCost, "預估費用不可小於 0。");
            await ValidateVendorAsync(model.VendorId, cancellationToken);

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var maintenance = await _db.AssetMaintenances
                .FirstOrDefaultAsync(x => x.Id == model.Id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的維修單。");

            EnsureStatus(maintenance.StatusCode, AssetMaintenanceStatusCodes.Requested, "只有待處理的維修單可以開始維修。");
            if (startedDate < maintenance.ReportedDate)
            {
                throw new InvalidOperationException($"送修日期不可早於報修日期（{maintenance.ReportedDate:yyyy-MM-dd}）。");
            }

            var movement = await BuildMovementAsync(
                maintenance.AssetId,
                AssetMovementCodes.SendRepair,
                startedDate,
                $"維修單 #{maintenance.Id}：送修",
                BuildMovementRemarks(
                    $"故障描述：{maintenance.FaultDescription}",
                    NormalizeOptional(model.StartRemarks) is { } startRemarks ? $"送修備註：{startRemarks}" : null),
                cancellationToken);
            var movementId = await _assetMovementService.CreateAsync(movement, userId, cancellationToken);

            var now = DateTime.UtcNow;
            maintenance.StatusCode = AssetMaintenanceStatusCodes.InProgress;
            maintenance.StartedDate = startedDate;
            maintenance.VendorId = model.VendorId;
            maintenance.EstimatedCost = model.EstimatedCost;
            maintenance.StartRemarks = NormalizeOptional(model.StartRemarks);
            maintenance.StartMovementId = movementId;
            maintenance.StartedBy = userId;
            maintenance.StartedAt = now;

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        public async Task CompleteAsync(
            AssetMaintenanceCompleteDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var completedDate = RequireWorkflowDate(model.CompletedDate, "請選擇完成日期。");
            EnsureNotFuture(completedDate, "完成日期不可晚於今天。");
            EnsureNonNegative(model.ActualCost, "實際費用不可小於 0。");

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var maintenance = await _db.AssetMaintenances
                .FirstOrDefaultAsync(x => x.Id == model.Id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的維修單。");

            EnsureStatus(maintenance.StatusCode, AssetMaintenanceStatusCodes.InProgress, "只有維修中的維修單可以完成。");
            if (maintenance.StartedDate.HasValue && completedDate < maintenance.StartedDate.Value)
            {
                throw new InvalidOperationException($"完成日期不可早於送修日期（{maintenance.StartedDate.Value:yyyy-MM-dd}）。");
            }

            var repairDescription = NormalizeRequired(model.RepairDescription, "請輸入維修內容。");
            var completionResult = NormalizeRequired(model.CompletionResult, "請輸入處理結果。");
            var movementRemarks = BuildMovementRemarks(
                $"維修內容：{repairDescription}",
                $"處理結果：{completionResult}",
                NormalizeOptional(model.CompleteRemarks) is { } completeRemarks ? $"完成備註：{completeRemarks}" : null);

            var movement = await BuildMovementAsync(
                maintenance.AssetId,
                AssetMovementCodes.RepairComplete,
                completedDate,
                $"維修單 #{maintenance.Id}：維修完成",
                movementRemarks,
                cancellationToken);
            var movementId = await _assetMovementService.CreateAsync(movement, userId, cancellationToken);

            var now = DateTime.UtcNow;
            maintenance.StatusCode = AssetMaintenanceStatusCodes.Completed;
            maintenance.CompletedDate = completedDate;
            maintenance.RepairDescription = repairDescription;
            maintenance.CompletionResult = completionResult;
            maintenance.ActualCost = model.ActualCost;
            maintenance.CompleteRemarks = NormalizeOptional(model.CompleteRemarks);
            maintenance.CompleteMovementId = movementId;
            maintenance.CompletedBy = userId;
            maintenance.CompletedAt = now;

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        public async Task CancelAsync(
            AssetMaintenanceCancelDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var cancelledDate = RequireWorkflowDate(model.CancelledDate, "請選擇取消日期。");
            EnsureNotFuture(cancelledDate, "取消日期不可晚於今天。");

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var maintenance = await _db.AssetMaintenances
                .FirstOrDefaultAsync(x => x.Id == model.Id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的維修單。");

            EnsureStatus(maintenance.StatusCode, AssetMaintenanceStatusCodes.Requested, "只有尚未開始維修的維修單可以取消。");
            if (cancelledDate < maintenance.ReportedDate)
            {
                throw new InvalidOperationException($"取消日期不可早於報修日期（{maintenance.ReportedDate:yyyy-MM-dd}）。");
            }

            maintenance.StatusCode = AssetMaintenanceStatusCodes.Cancelled;
            maintenance.CancelledDate = cancelledDate;
            maintenance.CancelReason = NormalizeRequired(model.CancelReason, "請輸入取消原因。");
            maintenance.CancelledBy = userId;
            maintenance.CancelledAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        private async Task<AssetMovementEditDto> BuildMovementAsync(
            int assetId,
            string movementTypeCode,
            DateTime movementDate,
            string reason,
            string? remarks,
            CancellationToken cancellationToken)
        {
            var model = await _assetMovementService.GetForCreateAsync(assetId, cancellationToken);
            var movementTypeId = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == AssetCodeTypes.MovementType &&
                            x.Code == movementTypeCode &&
                            x.IsActive)
                .Select(x => (int?)x.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException($"必要的資產異動類型「{movementTypeCode}」不存在或已停用。");

            model.MovementTypeId = movementTypeId;
            model.MovementDate = movementDate;
            model.Reason = reason;
            model.Remarks = remarks;
            return model;
        }

        private async Task EnsureAssetCanCreateMaintenanceAsync(int assetId, CancellationToken cancellationToken)
        {
            var asset = await _db.Assets.AsNoTracking()
                .Where(x => x.Id == assetId)
                .Select(x => new
                {
                    x.IsActive,
                    StatusCode = x.AssetStatus!.Code
                })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的資產資料。");

            if (!asset.IsActive)
            {
                throw new InvalidOperationException("此資產資料已封存，無法建立維修單。");
            }

            if (string.Equals(asset.StatusCode, AssetStatusCodes.Disposed, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("此資產已報廢，生命周期已結束，無法建立維修單。");
            }

            if (string.Equals(asset.StatusCode, AssetStatusCodes.Repair, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("此資產目前已是維修中狀態，請先確認既有維修紀錄。");
            }

            if (asset.StatusCode is not AssetStatusCodes.InUse and not AssetStatusCodes.Spare)
            {
                throw new InvalidOperationException("只有使用中或備用資產可以建立報修單。");
            }

            var hasOpenMaintenance = await _db.AssetMaintenances.AsNoTracking()
                .AnyAsync(x => x.AssetId == assetId &&
                               (x.StatusCode == AssetMaintenanceStatusCodes.Requested ||
                                x.StatusCode == AssetMaintenanceStatusCodes.InProgress),
                    cancellationToken);
            if (hasOpenMaintenance)
            {
                throw new InvalidOperationException("此資產已有未結束的維修單，無法重複報修。");
            }

            var hasOpenDisposal = await _db.AssetDisposals.AsNoTracking()
                .AnyAsync(x => x.AssetId == assetId && x.StatusCode == AssetDisposalStatusCodes.Requested, cancellationToken);
            if (hasOpenDisposal)
            {
                throw new InvalidOperationException("此資產已有待處理的報廢申請，無法建立維修單。");
            }
        }

        private async Task ValidateVendorAsync(int? vendorId, CancellationToken cancellationToken)
        {
            if (!vendorId.HasValue)
            {
                return;
            }

            var valid = await _db.Vendors.AsNoTracking()
                .AnyAsync(x => x.Id == vendorId.Value && x.IsActive, cancellationToken);
            if (!valid)
            {
                throw new InvalidOperationException("維修廠商不存在或已停用，請重新選擇。");
            }
        }

        private async Task PopulateListDisplayValuesAsync(
            IReadOnlyList<AssetMaintenanceListItemDto> items,
            CancellationToken cancellationToken)
        {
            foreach (var item in items)
            {
                item.StatusName = AssetMaintenanceText.StatusName(item.StatusCode);
            }

            var employeeIds = items
                .Where(x => x.CreatedBy.HasValue && x.CreatedBy.Value > 0 && x.CreatedBy.Value <= int.MaxValue)
                .Select(x => (int)x.CreatedBy!.Value)
                .Distinct()
                .ToList();

            var names = await GetEmployeeNamesAsync(employeeIds, cancellationToken);
            foreach (var item in items)
            {
                if (item.CreatedBy.HasValue &&
                    item.CreatedBy.Value > 0 &&
                    item.CreatedBy.Value <= int.MaxValue &&
                    names.TryGetValue((int)item.CreatedBy.Value, out var name))
                {
                    item.CreatedByName = name;
                }
            }
        }

        private async Task PopulateAuditNamesAsync(AssetMaintenanceDetailsDto item, CancellationToken cancellationToken)
        {
            var employeeIds = new[] { item.CreatedBy, item.StartedBy, item.CompletedBy, item.CancelledBy }
                .Where(x => x.HasValue && x.Value > 0 && x.Value <= int.MaxValue)
                .Select(x => (int)x!.Value)
                .Distinct()
                .ToList();

            var names = await GetEmployeeNamesAsync(employeeIds, cancellationToken);
            item.CreatedByName = GetEmployeeName(item.CreatedBy, names);
            item.StartedByName = GetEmployeeName(item.StartedBy, names);
            item.CompletedByName = GetEmployeeName(item.CompletedBy, names);
            item.CancelledByName = GetEmployeeName(item.CancelledBy, names);
        }

        private async Task<Dictionary<int, string>> GetEmployeeNamesAsync(
            IReadOnlyCollection<int> employeeIds,
            CancellationToken cancellationToken)
        {
            if (employeeIds.Count == 0)
            {
                return new Dictionary<int, string>();
            }

            return await _db.Employees.AsNoTracking()
                .Where(x => employeeIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);
        }

        private static string? GetEmployeeName(long? employeeId, IReadOnlyDictionary<int, string> names)
        {
            return employeeId.HasValue &&
                   employeeId.Value > 0 &&
                   employeeId.Value <= int.MaxValue &&
                   names.TryGetValue((int)employeeId.Value, out var name)
                ? name
                : null;
        }


        private static string? BuildMovementRemarks(params string?[] values)
        {
            var combined = string.Join("\n", values.Where(x => !string.IsNullOrWhiteSpace(x)));
            if (string.IsNullOrWhiteSpace(combined))
            {
                return null;
            }

            return combined.Length <= 1000 ? combined : combined[..1000];
        }

        private static void EnsureStatus(string actualStatus, string requiredStatus, string message)
        {
            if (!string.Equals(actualStatus, requiredStatus, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(message);
            }
        }

        private static DateTime RequireWorkflowDate(DateTime? value, string message)
            => value?.Date ?? throw new InvalidOperationException(message);

        private static void EnsureNotFuture(DateTime value, string message)
        {
            if (value > DateTime.Today)
            {
                throw new InvalidOperationException(message);
            }
        }

        private static void EnsureNonNegative(decimal? value, string message)
        {
            if (value.HasValue && value.Value < 0)
            {
                throw new InvalidOperationException(message);
            }
        }

        private static string NormalizeRequired(string? value, string errorMessage)
        {
            var normalized = value?.Trim();
            return string.IsNullOrWhiteSpace(normalized)
                ? throw new InvalidOperationException(errorMessage)
                : normalized;
        }

        private static string? NormalizeOptional(string? value)
        {
            var normalized = value?.Trim();
            return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
        }
    }
}
