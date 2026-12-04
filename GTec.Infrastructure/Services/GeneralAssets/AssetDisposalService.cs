using System.Data;
using GTec.Application.Common.Models;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.GeneralAssets
{
    public class AssetDisposalService : IAssetDisposalService
    {
        private static readonly HashSet<string> ValidStatusCodes = new(StringComparer.OrdinalIgnoreCase)
        {
            AssetDisposalStatusCodes.Requested,
            AssetDisposalStatusCodes.Completed,
            AssetDisposalStatusCodes.Cancelled
        };

        private readonly ApplicationDbContext _db;
        private readonly IAssetMovementService _assetMovementService;

        public AssetDisposalService(ApplicationDbContext db, IAssetMovementService assetMovementService)
        {
            _db = db;
            _assetMovementService = assetMovementService;
        }

        public async Task<PagedResult<AssetDisposalListItemDto>> GetPagedListAsync(
            AssetDisposalListFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : Math.Min(filter.PageSize, 100);

            var query = _db.AssetDisposals.AsNoTracking().AsQueryable();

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
                    x.DisposalReason.Contains(keyword) ||
                    x.DisposalMethod.Contains(keyword) ||
                    (x.Vendor != null && x.Vendor.VendorName.Contains(keyword)));
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var items = await query
                .OrderByDescending(x => x.StatusCode == AssetDisposalStatusCodes.Requested)
                .ThenByDescending(x => x.RequestedDate)
                .ThenByDescending(x => x.Id)
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new AssetDisposalListItemDto
                {
                    Id = x.Id,
                    AssetId = x.AssetId,
                    AssetDomainCode = x.Asset!.AssetDomainCode,
                    AssetNo = x.Asset.AssetNo ?? string.Empty,
                    AssetName = x.Asset.AssetName,
                    ComputerName = x.Asset.ComputerName,
                    StatusCode = x.StatusCode,
                    StatusName = x.StatusCode,
                    RequestedDate = x.RequestedDate,
                    DisposalReason = x.DisposalReason,
                    DisposalMethod = x.DisposalMethod,
                    DisposalDate = x.DisposalDate,
                    SaleAmount = x.SaleAmount,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt
                })
                .ToListAsync(cancellationToken);

            await PopulateListDisplayValuesAsync(items, cancellationToken);

            return new PagedResult<AssetDisposalListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<IReadOnlyList<AssetDisposalListItemDto>> GetListByAssetIdAsync(
            int assetId,
            CancellationToken cancellationToken = default)
        {
            var items = await _db.AssetDisposals.AsNoTracking()
                .Where(x => x.AssetId == assetId)
                .OrderByDescending(x => x.StatusCode == AssetDisposalStatusCodes.Requested)
                .ThenByDescending(x => x.RequestedDate)
                .ThenByDescending(x => x.Id)
                .Select(x => new AssetDisposalListItemDto
                {
                    Id = x.Id,
                    AssetId = x.AssetId,
                    AssetDomainCode = x.Asset!.AssetDomainCode,
                    AssetNo = x.Asset.AssetNo ?? string.Empty,
                    AssetName = x.Asset.AssetName,
                    ComputerName = x.Asset.ComputerName,
                    StatusCode = x.StatusCode,
                    StatusName = x.StatusCode,
                    RequestedDate = x.RequestedDate,
                    DisposalReason = x.DisposalReason,
                    DisposalMethod = x.DisposalMethod,
                    DisposalDate = x.DisposalDate,
                    SaleAmount = x.SaleAmount,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt
                })
                .ToListAsync(cancellationToken);

            await PopulateListDisplayValuesAsync(items, cancellationToken);
            return items;
        }

        public async Task<AssetDisposalDetailsDto?> GetDetailsAsync(int id, CancellationToken cancellationToken = default)
        {
            var item = await _db.AssetDisposals.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new AssetDisposalDetailsDto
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
                    RequestedDate = x.RequestedDate,
                    DisposalReason = x.DisposalReason,
                    DisposalMethod = x.DisposalMethod,
                    ResidualValue = x.ResidualValue,
                    SaleAmount = x.SaleAmount,
                    VendorId = x.VendorId,
                    VendorName = x.Vendor != null ? x.Vendor.VendorName : null,
                    Remarks = x.Remarks,
                    DisposalDate = x.DisposalDate,
                    ConfirmationRemarks = x.ConfirmationRemarks,
                    CancelledDate = x.CancelledDate,
                    CancelReason = x.CancelReason,
                    RetireMovementId = x.RetireMovementId,
                    DisposeMovementId = x.DisposeMovementId,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt,
                    ConfirmedBy = x.ConfirmedBy,
                    ConfirmedAt = x.ConfirmedAt,
                    CancelledBy = x.CancelledBy,
                    CancelledAt = x.CancelledAt
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (item == null)
            {
                return null;
            }

            item.StatusName = AssetDisposalText.StatusName(item.StatusCode);
            await PopulateAuditNamesAsync(item, cancellationToken);
            return item;
        }

        public async Task<AssetDisposalCreateDto> GetForCreateAsync(int assetId, CancellationToken cancellationToken = default)
        {
            await EnsureAssetCanCreateDisposalAsync(assetId, cancellationToken);
            return new AssetDisposalCreateDto
            {
                AssetId = assetId,
                RequestedDate = DateTime.Today
            };
        }

        public async Task<AssetDisposalConfirmDto> GetForConfirmAsync(int id, CancellationToken cancellationToken = default)
        {
            var item = await _db.AssetDisposals.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new { x.Id, x.StatusCode, x.RequestedDate })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的報廢申請。");

            EnsureStatus(item.StatusCode, AssetDisposalStatusCodes.Requested, "只有待處理的報廢申請可以確認報廢。");
            return new AssetDisposalConfirmDto
            {
                Id = item.Id,
                DisposalDate = DateTime.Today < item.RequestedDate ? item.RequestedDate : DateTime.Today
            };
        }

        public async Task<AssetDisposalCancelDto> GetForCancelAsync(int id, CancellationToken cancellationToken = default)
        {
            var item = await _db.AssetDisposals.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new { x.Id, x.StatusCode, x.RequestedDate })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的報廢申請。");

            EnsureStatus(item.StatusCode, AssetDisposalStatusCodes.Requested, "只有待處理的報廢申請可以取消。");
            return new AssetDisposalCancelDto
            {
                Id = item.Id,
                CancelledDate = DateTime.Today < item.RequestedDate ? item.RequestedDate : DateTime.Today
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
            AssetDisposalCreateDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var requestedDate = RequireWorkflowDate(model.RequestedDate, "請選擇申請日期。");
            EnsureNotFuture(requestedDate, "申請日期不可晚於今天。");
            EnsureNonNegative(model.ResidualValue, "帳面殘值不可小於 0。");
            EnsureNonNegative(model.SaleAmount, "出售／回收金額不可小於 0。");
            await ValidateVendorAsync(model.VendorId, cancellationToken);

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            await EnsureAssetCanCreateDisposalAsync(model.AssetId, cancellationToken);

            var disposal = new AssetDisposal
            {
                AssetId = model.AssetId,
                StatusCode = AssetDisposalStatusCodes.Requested,
                RequestedDate = requestedDate,
                DisposalReason = NormalizeRequired(model.DisposalReason, "請輸入報廢原因。"),
                DisposalMethod = NormalizeRequired(model.DisposalMethod, "請輸入處理方式。"),
                ResidualValue = model.ResidualValue,
                SaleAmount = model.SaleAmount,
                VendorId = model.VendorId,
                Remarks = NormalizeOptional(model.Remarks),
                CreatedBy = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.AssetDisposals.Add(disposal);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return disposal.Id;
        }

        public async Task ConfirmAsync(
            AssetDisposalConfirmDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var disposalDate = RequireWorkflowDate(model.DisposalDate, "請選擇報廢日期。");
            EnsureNotFuture(disposalDate, "報廢日期不可晚於今天。");

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var disposal = await _db.AssetDisposals
                .FirstOrDefaultAsync(x => x.Id == model.Id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的報廢申請。");

            EnsureStatus(disposal.StatusCode, AssetDisposalStatusCodes.Requested, "只有待處理的報廢申請可以確認報廢。");
            if (disposalDate < disposal.RequestedDate)
            {
                throw new InvalidOperationException($"報廢日期不可早於申請日期（{disposal.RequestedDate:yyyy-MM-dd}）。");
            }

            var assetState = await EnsureAssetCanConfirmDisposalAsync(disposal.AssetId, cancellationToken);
            int? retireMovementId = null;

            if (assetState.StatusCode is AssetStatusCodes.InUse or AssetStatusCodes.Spare)
            {
                var retireMovement = await BuildMovementAsync(
                    disposal.AssetId,
                    AssetMovementCodes.Retire,
                    disposalDate,
                    $"報廢申請 #{disposal.Id}：轉待汰換",
                    BuildMovementRemarks(
                        $"報廢原因：{disposal.DisposalReason}",
                        $"處理方式：{disposal.DisposalMethod}"),
                    cancellationToken);
                retireMovementId = await _assetMovementService.CreateForDisposalWorkflowAsync(retireMovement, userId, cancellationToken);
            }

            var disposeMovement = await BuildMovementAsync(
                disposal.AssetId,
                AssetMovementCodes.Dispose,
                disposalDate,
                $"報廢申請 #{disposal.Id}：確認報廢",
                BuildMovementRemarks(
                    $"報廢原因：{disposal.DisposalReason}",
                    $"處理方式：{disposal.DisposalMethod}",
                    NormalizeOptional(model.ConfirmationRemarks) is { } confirmationRemarks ? $"確認備註：{confirmationRemarks}" : null),
                cancellationToken);
            var disposeMovementId = await _assetMovementService.CreateForDisposalWorkflowAsync(disposeMovement, userId, cancellationToken);

            var now = DateTime.UtcNow;
            disposal.StatusCode = AssetDisposalStatusCodes.Completed;
            disposal.DisposalDate = disposalDate;
            disposal.ConfirmationRemarks = NormalizeOptional(model.ConfirmationRemarks);
            disposal.RetireMovementId = retireMovementId;
            disposal.DisposeMovementId = disposeMovementId;
            disposal.ConfirmedBy = userId;
            disposal.ConfirmedAt = now;

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        public async Task CancelAsync(
            AssetDisposalCancelDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var cancelledDate = RequireWorkflowDate(model.CancelledDate, "請選擇取消日期。");
            EnsureNotFuture(cancelledDate, "取消日期不可晚於今天。");

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var disposal = await _db.AssetDisposals
                .FirstOrDefaultAsync(x => x.Id == model.Id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的報廢申請。");

            EnsureStatus(disposal.StatusCode, AssetDisposalStatusCodes.Requested, "只有待處理的報廢申請可以取消。");
            if (cancelledDate < disposal.RequestedDate)
            {
                throw new InvalidOperationException($"取消日期不可早於申請日期（{disposal.RequestedDate:yyyy-MM-dd}）。");
            }

            disposal.StatusCode = AssetDisposalStatusCodes.Cancelled;
            disposal.CancelledDate = cancelledDate;
            disposal.CancelReason = NormalizeRequired(model.CancelReason, "請輸入取消原因。");
            disposal.CancelledBy = userId;
            disposal.CancelledAt = DateTime.UtcNow;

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
                .Where(x => x.CodeType == AssetCodeTypes.MovementType && x.Code == movementTypeCode && x.IsActive)
                .Select(x => (int?)x.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException($"必要的資產異動類型「{movementTypeCode}」不存在或已停用。");

            model.MovementTypeId = movementTypeId;
            model.MovementDate = movementDate;
            model.Reason = reason;
            model.Remarks = remarks;
            return model;
        }

        private async Task EnsureAssetCanCreateDisposalAsync(int assetId, CancellationToken cancellationToken)
        {
            var asset = await _db.Assets.AsNoTracking()
                .Where(x => x.Id == assetId)
                .Select(x => new { x.IsActive, StatusCode = x.AssetStatus!.Code })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的資產資料。");

            if (!asset.IsActive)
            {
                throw new InvalidOperationException("此資產資料已封存，無法建立報廢申請。");
            }

            if (asset.StatusCode is AssetStatusCodes.Repair or AssetStatusCodes.Disposed)
            {
                throw new InvalidOperationException(asset.StatusCode == AssetStatusCodes.Repair
                    ? "維修中的資產不能建立報廢申請，請先完成維修流程。"
                    : "此資產已報廢，生命周期已結束。");
            }

            if (asset.StatusCode is not AssetStatusCodes.InUse and not AssetStatusCodes.Spare and not AssetStatusCodes.Retired)
            {
                throw new InvalidOperationException("只有使用中、備用或待汰換資產可以建立報廢申請。");
            }

            await EnsureNoBlockingWorkflowAsync(assetId, cancellationToken);

            var hasOpenDisposal = await _db.AssetDisposals.AsNoTracking()
                .AnyAsync(x => x.AssetId == assetId && x.StatusCode == AssetDisposalStatusCodes.Requested, cancellationToken);
            if (hasOpenDisposal)
            {
                throw new InvalidOperationException("此資產已有待處理的報廢申請，無法重複建立。");
            }
        }

        private async Task<(string StatusCode, string StatusName)> EnsureAssetCanConfirmDisposalAsync(
            int assetId,
            CancellationToken cancellationToken)
        {
            var asset = await _db.Assets.AsNoTracking()
                .Where(x => x.Id == assetId)
                .Select(x => new { x.IsActive, StatusCode = x.AssetStatus!.Code, StatusName = x.AssetStatus.Name })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的資產資料。");

            if (!asset.IsActive)
            {
                throw new InvalidOperationException("此資產資料已封存，無法確認報廢。");
            }

            if (asset.StatusCode is not AssetStatusCodes.InUse and not AssetStatusCodes.Spare and not AssetStatusCodes.Retired)
            {
                throw new InvalidOperationException($"資產目前狀態為「{asset.StatusName}」，無法確認報廢。");
            }

            await EnsureNoBlockingWorkflowAsync(assetId, cancellationToken);
            return (asset.StatusCode, asset.StatusName);
        }

        private async Task EnsureNoBlockingWorkflowAsync(int assetId, CancellationToken cancellationToken)
        {
            var hasOpenLoan = await _db.AssetLoans.AsNoTracking()
                .AnyAsync(x => x.AssetId == assetId && x.StatusCode == AssetLoanStatusCodes.Borrowed, cancellationToken);
            if (hasOpenLoan)
            {
                throw new InvalidOperationException("此資產有未歸還的借用單，請先完成歸還後再進行報廢。");
            }

            var hasOpenMaintenance = await _db.AssetMaintenances.AsNoTracking()
                .AnyAsync(x => x.AssetId == assetId &&
                               (x.StatusCode == AssetMaintenanceStatusCodes.Requested ||
                                x.StatusCode == AssetMaintenanceStatusCodes.InProgress),
                    cancellationToken);
            if (hasOpenMaintenance)
            {
                throw new InvalidOperationException("此資產有未結束的維修單，請先完成或取消維修流程後再進行報廢。");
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
                throw new InvalidOperationException("回收／處理廠商不存在或已停用，請重新選擇。");
            }
        }

        private async Task PopulateListDisplayValuesAsync(
            IReadOnlyList<AssetDisposalListItemDto> items,
            CancellationToken cancellationToken)
        {
            foreach (var item in items)
            {
                item.StatusName = AssetDisposalText.StatusName(item.StatusCode);
            }

            var employeeIds = items
                .Where(x => x.CreatedBy.HasValue && x.CreatedBy.Value > 0 && x.CreatedBy.Value <= int.MaxValue)
                .Select(x => (int)x.CreatedBy!.Value)
                .Distinct()
                .ToList();

            var names = await GetEmployeeNamesAsync(employeeIds, cancellationToken);
            foreach (var item in items)
            {
                if (item.CreatedBy.HasValue && item.CreatedBy.Value > 0 && item.CreatedBy.Value <= int.MaxValue &&
                    names.TryGetValue((int)item.CreatedBy.Value, out var name))
                {
                    item.CreatedByName = name;
                }
            }
        }

        private async Task PopulateAuditNamesAsync(AssetDisposalDetailsDto item, CancellationToken cancellationToken)
        {
            var employeeIds = new[] { item.CreatedBy, item.ConfirmedBy, item.CancelledBy }
                .Where(x => x.HasValue && x.Value > 0 && x.Value <= int.MaxValue)
                .Select(x => (int)x!.Value)
                .Distinct()
                .ToList();

            var names = await GetEmployeeNamesAsync(employeeIds, cancellationToken);
            item.CreatedByName = GetEmployeeName(item.CreatedBy, names);
            item.ConfirmedByName = GetEmployeeName(item.ConfirmedBy, names);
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
            => employeeId.HasValue && employeeId.Value > 0 && employeeId.Value <= int.MaxValue &&
               names.TryGetValue((int)employeeId.Value, out var name)
                ? name
                : null;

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
