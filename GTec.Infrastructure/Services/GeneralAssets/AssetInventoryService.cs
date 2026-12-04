using GTec.Application.Common.Models;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.GeneralAssets
{
    public class AssetInventoryService : IAssetInventoryService
    {
        private static readonly HashSet<string> ValidScopeCodes = new(StringComparer.OrdinalIgnoreCase)
        {
            AssetInventoryScopeCodes.All,
            AssetInventoryScopeCodes.Location,
            AssetInventoryScopeCodes.Group,
            AssetInventoryScopeCodes.Category
        };

        private static readonly HashSet<string> ValidResultCodes = new(StringComparer.OrdinalIgnoreCase)
        {
            AssetInventoryResultCodes.Normal,
            AssetInventoryResultCodes.NotFound,
            AssetInventoryResultCodes.EmployeeMismatch,
            AssetInventoryResultCodes.LocationMismatch,
            AssetInventoryResultCodes.ConditionAbnormal,
            AssetInventoryResultCodes.Other
        };

        private readonly ApplicationDbContext _db;

        public AssetInventoryService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<AssetInventoryListItemDto>> GetPagedListAsync(
            AssetInventoryListFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : Math.Min(filter.PageSize, 100);

            var query = _db.AssetInventories.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.AssetDomainCode))
            {
                var assetDomainCode = filter.AssetDomainCode.Trim().ToUpperInvariant();
                if (AssetDomainCodes.IsKnown(assetDomainCode))
                {
                    filter.AssetDomainCode = assetDomainCode;
                    query = query.Where(x => x.AssetDomainCode == assetDomainCode);
                }
            }

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.InventoryName.Contains(keyword) ||
                    x.Company!.CompanyName.Contains(keyword));
            }

            if (!string.IsNullOrWhiteSpace(filter.Status))
            {
                var status = filter.Status.Trim();
                query = query.Where(x => x.Status == status);
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var items = await query
                .OrderByDescending(x => x.InventoryDate)
                .ThenByDescending(x => x.Id)
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new AssetInventoryListItemDto
                {
                    Id = x.Id,
                    InventoryName = x.InventoryName,
                    AssetDomainCode = x.AssetDomainCode,
                    AssetDomainName = x.AssetDomainCode,
                    InventoryDate = x.InventoryDate,
                    CompanyName = x.Company!.CompanyName,
                    ScopeType = x.ScopeType,
                    ScopeName = x.ScopeType,
                    ScopeConditionName = x.ScopeType == AssetInventoryScopeCodes.Location
                        ? (x.AssetLocation != null ? x.AssetLocation.Name : null)
                        : x.ScopeType == AssetInventoryScopeCodes.Group
                            ? (x.AssetCategoryGroup != null ? x.AssetCategoryGroup.Name : null)
                            : x.ScopeType == AssetInventoryScopeCodes.Category
                                ? (x.AssetCategory != null ? x.AssetCategory.Name : null)
                                : null,
                    Status = x.Status,
                    TotalCount = x.Items.Count,
                    CheckedCount = x.Items.Count(i => i.ResultCode != null),
                    DifferenceCount = x.Items.Count(i => i.ResultCode != null && i.ResultCode != AssetInventoryResultCodes.Normal),
                    UnresolvedDifferenceCount = x.Items.Count(i => i.ResultCode != null && i.ResultCode != AssetInventoryResultCodes.Normal && !i.IsDifferenceResolved)
                })
                .ToListAsync(cancellationToken);

            foreach (var item in items)
            {
                item.AssetDomainName = AssetDomainText.Name(item.AssetDomainCode);
                item.ScopeName = AssetInventoryText.ScopeName(item.ScopeType);
            }

            return new PagedResult<AssetInventoryListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<AssetInventoryDetailsDto?> GetDetailsAsync(int id, CancellationToken cancellationToken = default)
        {
            var inventory = await _db.AssetInventories.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new AssetInventoryDto
                {
                    Id = x.Id,
                    InventoryName = x.InventoryName,
                    AssetDomainCode = x.AssetDomainCode,
                    AssetDomainName = x.AssetDomainCode,
                    InventoryDate = x.InventoryDate,
                    CompanyId = x.CompanyId,
                    CompanyName = x.Company!.CompanyName,
                    ScopeType = x.ScopeType,
                    ScopeName = x.ScopeType,
                    AssetLocationId = x.AssetLocationId,
                    AssetLocationName = x.AssetLocation != null ? x.AssetLocation.Name : null,
                    AssetCategoryGroupId = x.AssetCategoryGroupId,
                    AssetCategoryGroupName = x.AssetCategoryGroup != null ? x.AssetCategoryGroup.Name : null,
                    AssetCategoryId = x.AssetCategoryId,
                    AssetCategoryName = x.AssetCategory != null ? x.AssetCategory.Name : null,
                    Status = x.Status,
                    Remarks = x.Remarks,
                    TotalCount = x.Items.Count,
                    CheckedCount = x.Items.Count(i => i.ResultCode != null),
                    NormalCount = x.Items.Count(i => i.ResultCode == AssetInventoryResultCodes.Normal),
                    DifferenceCount = x.Items.Count(i => i.ResultCode != null && i.ResultCode != AssetInventoryResultCodes.Normal),
                    PendingCount = x.Items.Count(i => i.ResultCode == null),
                    UnresolvedDifferenceCount = x.Items.Count(i => i.ResultCode != null && i.ResultCode != AssetInventoryResultCodes.Normal && !i.IsDifferenceResolved),
                    CreatedAt = x.CreatedAt,
                    CompletedAt = x.CompletedAt
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (inventory == null)
            {
                return null;
            }

            inventory.AssetDomainName = AssetDomainText.Name(inventory.AssetDomainCode);
            inventory.ScopeName = AssetInventoryText.ScopeName(inventory.ScopeType);

            var items = await _db.AssetInventoryItems.AsNoTracking()
                .Where(x => x.AssetInventoryId == id)
                .OrderBy(x => x.SnapshotAssetNo == null)
                .ThenBy(x => x.SnapshotAssetNo)
                .ThenBy(x => x.Id)
                .Select(x => new AssetInventoryItemListItemDto
                {
                    Id = x.Id,
                    AssetInventoryId = x.AssetInventoryId,
                    AssetId = x.AssetId,
                    AssetNo = x.SnapshotAssetNo,
                    AssetName = x.SnapshotAssetName,
                    ComputerName = x.SnapshotComputerName,
                    AssetCategoryName = x.SnapshotAssetCategoryName,
                    AssetStatusName = x.SnapshotAssetStatusName,
                    DepartmentName = x.SnapshotDepartmentName,
                    AssignedEmployeeName = x.SnapshotAssignedEmployeeName,
                    AssetLocationName = x.SnapshotAssetLocationName,
                    ResultCode = x.ResultCode,
                    ResultName = x.ResultCode ?? string.Empty,
                    ActualAssignedEmployeeName = x.ActualAssignedEmployee != null ? x.ActualAssignedEmployee.DisplayName : null,
                    ActualAssetLocationName = x.ActualAssetLocation != null ? x.ActualAssetLocation.Name : null,
                    DifferenceDescription = x.DifferenceDescription,
                    Remarks = x.Remarks,
                    CheckedAt = x.CheckedAt,
                    IsDifferenceResolved = x.IsDifferenceResolved,
                    ResolutionNote = x.ResolutionNote,
                    ResolutionMovementId = x.ResolutionMovementId,
                    ResolvedAt = x.ResolvedAt
                })
                .ToListAsync(cancellationToken);

            foreach (var item in items)
            {
                item.ResultName = AssetInventoryText.ResultName(item.ResultCode);
            }

            return new AssetInventoryDetailsDto
            {
                Inventory = inventory,
                Items = items
            };
        }

        public async Task<int> CreateAsync(
            AssetInventoryCreateDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var inventoryName = model.InventoryName?.Trim();
            if (string.IsNullOrWhiteSpace(inventoryName))
            {
                throw new InvalidOperationException("請輸入盤點名稱。");
            }

            var assetDomainCode = (model.AssetDomainCode ?? string.Empty).Trim().ToUpperInvariant();
            if (!AssetDomainCodes.IsKnown(assetDomainCode))
            {
                throw new InvalidOperationException("請選擇有效的盤點資產類型。");
            }

            if (assetDomainCode != AssetDomainCodes.It && assetDomainCode != AssetDomainCodes.General)
            {
                throw new InvalidOperationException("目前僅支援電腦資產與總務資產盤點。");
            }

            if (!model.CompanyId.HasValue || model.CompanyId.Value <= 0)
            {
                throw new InvalidOperationException("請選擇所屬公司。");
            }

            if (!model.InventoryDate.HasValue)
            {
                throw new InvalidOperationException("請選擇盤點基準日。");
            }

            var scopeType = (model.ScopeType ?? string.Empty).Trim().ToUpperInvariant();
            if (!ValidScopeCodes.Contains(scopeType))
            {
                throw new InvalidOperationException("請選擇有效的盤點範圍。");
            }

            if (scopeType == AssetInventoryScopeCodes.Location && !model.AssetLocationId.HasValue)
            {
                throw new InvalidOperationException("指定所在地點盤點時，請選擇所在地點。");
            }

            if (scopeType == AssetInventoryScopeCodes.Group && !model.AssetCategoryGroupId.HasValue)
            {
                throw new InvalidOperationException("指定資產群組盤點時，請選擇資產群組。");
            }

            if (scopeType == AssetInventoryScopeCodes.Category && !model.AssetCategoryId.HasValue)
            {
                throw new InvalidOperationException("指定資產類別盤點時，請選擇資產類別。");
            }

            if (scopeType == AssetInventoryScopeCodes.Location)
            {
                var locationExists = await _db.CommonCodes.AsNoTracking()
                    .AnyAsync(x => x.Id == model.AssetLocationId!.Value
                                   && x.IsActive
                                   && x.CodeType == AssetCodeTypes.Location,
                        cancellationToken);
                if (!locationExists)
                {
                    throw new InvalidOperationException("所在地點不存在或已停用。");
                }
            }

            string? assetCategoryGroupCode = null;
            if (scopeType == AssetInventoryScopeCodes.Group)
            {
                if (assetDomainCode != AssetDomainCodes.General)
                {
                    throw new InvalidOperationException("目前只有總務資產支援依資產群組建立盤點。");
                }

                assetCategoryGroupCode = await GetGeneralCategoryGroupCodeAsync(
                    model.AssetCategoryGroupId,
                    cancellationToken);
            }

            if (scopeType == AssetInventoryScopeCodes.Category)
            {
                var categoryExists = await IsCategoryInDomainAsync(
                    assetDomainCode,
                    model.AssetCategoryGroupId,
                    model.AssetCategoryId!.Value,
                    cancellationToken);
                if (!categoryExists)
                {
                    throw new InvalidOperationException("資產類別不存在、已停用，或不屬於所選資產類型／資產群組。");
                }
            }

            var companyExists = await _db.Companies.AsNoTracking()
                .AnyAsync(x => x.Id == model.CompanyId.Value && x.IsActive, cancellationToken);
            if (!companyExists)
            {
                throw new InvalidOperationException("所屬公司不存在或已停用。");
            }

            var assetQuery = _db.Assets.AsNoTracking()
                .Where(x => x.IsActive
                            && x.AssetDomainCode == assetDomainCode
                            && x.CompanyId == model.CompanyId.Value
                            && x.AssetStatus!.Code != AssetStatusCodes.Disposed);

            if (scopeType == AssetInventoryScopeCodes.Location)
            {
                assetQuery = assetQuery.Where(x => x.AssetLocationId == model.AssetLocationId);
            }
            else if (scopeType == AssetInventoryScopeCodes.Group)
            {
                assetQuery = assetQuery.Where(x => x.AssetCategory!.CodeGroup == assetCategoryGroupCode);
            }
            else if (scopeType == AssetInventoryScopeCodes.Category)
            {
                assetQuery = assetQuery.Where(x => x.AssetCategoryId == model.AssetCategoryId);
            }

            var snapshots = await assetQuery
                .OrderBy(x => x.AssetNo == null)
                .ThenBy(x => x.AssetNo)
                .Select(x => new
                {
                    x.Id,
                    x.AssetDomainCode,
                    x.AssetNo,
                    x.AssetName,
                    x.ComputerName,
                    x.CompanyId,
                    CompanyName = x.Company!.CompanyName,
                    x.DepartmentId,
                    DepartmentName = x.Department != null ? x.Department.DepartmentName : null,
                    x.AssignedEmployeeId,
                    AssignedEmployeeName = x.AssignedEmployee != null ? x.AssignedEmployee.DisplayName : null,
                    x.AssetCategoryId,
                    AssetCategoryName = x.AssetCategory!.Name,
                    x.AssetStatusId,
                    AssetStatusName = x.AssetStatus!.Name,
                    x.AssetLocationId,
                    AssetLocationName = x.AssetLocation != null ? x.AssetLocation.Name : null
                })
                .ToListAsync(cancellationToken);

            if (snapshots.Count == 0)
            {
                throw new InvalidOperationException("目前盤點範圍內沒有可建立盤點快照的有效資產。");
            }

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            var now = DateTime.UtcNow;
            var inventory = new AssetInventory
            {
                InventoryName = inventoryName,
                AssetDomainCode = assetDomainCode,
                InventoryDate = model.InventoryDate.Value.Date,
                CompanyId = model.CompanyId.Value,
                ScopeType = scopeType,
                AssetLocationId = scopeType == AssetInventoryScopeCodes.Location ? model.AssetLocationId : null,
                AssetCategoryGroupId = scopeType == AssetInventoryScopeCodes.Group ? model.AssetCategoryGroupId : null,
                AssetCategoryId = scopeType == AssetInventoryScopeCodes.Category ? model.AssetCategoryId : null,
                Status = AssetInventoryStatusCodes.InProgress,
                Remarks = Normalize(model.Remarks),
                CreatedBy = userId,
                CreatedAt = now
            };

            _db.AssetInventories.Add(inventory);
            await _db.SaveChangesAsync(cancellationToken);

            var inventoryItems = snapshots.Select(x => new AssetInventoryItem
            {
                AssetInventoryId = inventory.Id,
                AssetId = x.Id,
                SnapshotAssetDomainCode = x.AssetDomainCode,
                SnapshotAssetNo = x.AssetNo,
                SnapshotAssetName = x.AssetName,
                SnapshotComputerName = x.ComputerName,
                SnapshotCompanyId = x.CompanyId,
                SnapshotCompanyName = x.CompanyName,
                SnapshotDepartmentId = x.DepartmentId,
                SnapshotDepartmentName = x.DepartmentName,
                SnapshotAssignedEmployeeId = x.AssignedEmployeeId,
                SnapshotAssignedEmployeeName = x.AssignedEmployeeName,
                SnapshotAssetCategoryId = x.AssetCategoryId,
                SnapshotAssetCategoryName = x.AssetCategoryName,
                SnapshotAssetStatusId = x.AssetStatusId,
                SnapshotAssetStatusName = x.AssetStatusName,
                SnapshotAssetLocationId = x.AssetLocationId,
                SnapshotAssetLocationName = x.AssetLocationName,
                IsDifferenceResolved = false
            }).ToList();

            _db.AssetInventoryItems.AddRange(inventoryItems);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return inventory.Id;
        }

        public async Task<AssetInventoryItemEditDto> GetItemForEditAsync(int itemId, CancellationToken cancellationToken = default)
        {
            var model = await _db.AssetInventoryItems.AsNoTracking()
                .Where(x => x.Id == itemId)
                .Select(x => new AssetInventoryItemEditDto
                {
                    Id = x.Id,
                    AssetInventoryId = x.AssetInventoryId,
                    AssetId = x.AssetId,
                    AssetNo = x.SnapshotAssetNo,
                    AssetName = x.SnapshotAssetName,
                    ComputerName = x.SnapshotComputerName,
                    SnapshotAssignedEmployeeName = x.SnapshotAssignedEmployeeName,
                    SnapshotAssetLocationName = x.SnapshotAssetLocationName,
                    ResultCode = x.ResultCode,
                    ActualAssignedEmployeeId = x.ActualAssignedEmployeeId,
                    ActualAssetLocationId = x.ActualAssetLocationId,
                    DifferenceDescription = x.DifferenceDescription,
                    Remarks = x.Remarks
                })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的盤點項目。");

            var status = await _db.AssetInventories.AsNoTracking()
                .Where(x => x.Id == model.AssetInventoryId)
                .Select(x => x.Status)
                .FirstAsync(cancellationToken);

            if (string.Equals(status, AssetInventoryStatusCodes.Completed, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("此盤點作業已結案，無法再修改盤點結果。");
            }

            return model;
        }

        public async Task UpdateItemAsync(
            AssetInventoryItemEditDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var entity = await _db.AssetInventoryItems
                .Include(x => x.AssetInventory)
                .FirstOrDefaultAsync(x => x.Id == model.Id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的盤點項目。");

            if (entity.AssetInventory == null || entity.AssetInventoryId != model.AssetInventoryId)
            {
                throw new InvalidOperationException("盤點項目資料不一致。");
            }

            if (string.Equals(entity.AssetInventory.Status, AssetInventoryStatusCodes.Completed, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("此盤點作業已結案，無法再修改盤點結果。");
            }

            var resultCode = (model.ResultCode ?? string.Empty).Trim().ToUpperInvariant();
            if (!ValidResultCodes.Contains(resultCode))
            {
                throw new InvalidOperationException("請選擇有效的盤點結果。");
            }

            if (resultCode == AssetInventoryResultCodes.EmployeeMismatch)
            {
                if (!model.ActualAssignedEmployeeId.HasValue)
                {
                    throw new InvalidOperationException("使用人不符時，請選擇實際使用人。");
                }

                var employeeExists = await _db.Employees.AsNoTracking()
                    .AnyAsync(x => x.Id == model.ActualAssignedEmployeeId.Value && x.IsActive, cancellationToken);
                if (!employeeExists)
                {
                    throw new InvalidOperationException("實際使用人不存在或已停用。");
                }

                if (model.ActualAssignedEmployeeId == entity.SnapshotAssignedEmployeeId)
                {
                    throw new InvalidOperationException("實際使用人與帳面使用人相同，請改選「正常」或其他盤點結果。");
                }
            }

            if (resultCode == AssetInventoryResultCodes.LocationMismatch)
            {
                if (!model.ActualAssetLocationId.HasValue)
                {
                    throw new InvalidOperationException("所在地點不符時，請選擇實際所在地點。");
                }

                var locationExists = await _db.CommonCodes.AsNoTracking()
                    .AnyAsync(x => x.Id == model.ActualAssetLocationId.Value
                                   && x.IsActive
                                   && x.CodeType == AssetCodeTypes.Location,
                        cancellationToken);
                if (!locationExists)
                {
                    throw new InvalidOperationException("實際所在地點不存在或已停用。");
                }

                if (model.ActualAssetLocationId == entity.SnapshotAssetLocationId)
                {
                    throw new InvalidOperationException("實際所在地點與帳面所在地點相同，請改選「正常」或其他盤點結果。");
                }
            }

            if (AssetInventoryResultCodes.IsDifference(resultCode)
                && string.IsNullOrWhiteSpace(model.DifferenceDescription))
            {
                throw new InvalidOperationException("盤點結果有差異時，請輸入差異說明。");
            }

            entity.ResultCode = resultCode;
            entity.ActualAssignedEmployeeId = resultCode == AssetInventoryResultCodes.EmployeeMismatch
                ? model.ActualAssignedEmployeeId
                : null;
            entity.ActualAssetLocationId = resultCode == AssetInventoryResultCodes.LocationMismatch
                ? model.ActualAssetLocationId
                : null;
            entity.DifferenceDescription = AssetInventoryResultCodes.IsDifference(resultCode)
                ? Normalize(model.DifferenceDescription)
                : null;
            entity.Remarks = Normalize(model.Remarks);
            entity.CheckedBy = userId;
            entity.CheckedAt = DateTime.UtcNow;

            if (resultCode == AssetInventoryResultCodes.Normal)
            {
                entity.IsDifferenceResolved = true;
                entity.ResolutionNote = null;
                entity.ResolutionMovementId = null;
                entity.ResolvedBy = userId;
                entity.ResolvedAt = entity.CheckedAt;
            }
            else
            {
                entity.IsDifferenceResolved = false;
                entity.ResolutionNote = null;
                entity.ResolutionMovementId = null;
                entity.ResolvedBy = null;
                entity.ResolvedAt = null;
            }

            entity.AssetInventory.UpdatedBy = userId;
            entity.AssetInventory.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<AssetInventoryResolveDto> GetForResolveAsync(int itemId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.AssetInventoryItems.AsNoTracking()
                .Include(x => x.AssetInventory)
                .FirstOrDefaultAsync(x => x.Id == itemId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的盤點項目。");

            EnsureDifferenceCanBeResolved(entity);
            if (AssetInventoryResultCodes.RequiresMovement(entity.ResultCode))
            {
                throw new InvalidOperationException("使用人或所在地點差異必須透過資產異動處理，不能直接標記完成。");
            }

            return new AssetInventoryResolveDto
            {
                Id = entity.Id,
                AssetInventoryId = entity.AssetInventoryId,
                AssetId = entity.AssetId,
                AssetNo = entity.SnapshotAssetNo,
                AssetName = entity.SnapshotAssetName,
                ResultName = AssetInventoryText.ResultName(entity.ResultCode),
                DifferenceDescription = entity.DifferenceDescription,
                ResolutionNote = entity.ResolutionNote
            };
        }

        public async Task ResolveDifferenceAsync(
            AssetInventoryResolveDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var entity = await _db.AssetInventoryItems
                .Include(x => x.AssetInventory)
                .FirstOrDefaultAsync(x => x.Id == model.Id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的盤點項目。");

            EnsureDifferenceCanBeResolved(entity);

            if (AssetInventoryResultCodes.RequiresMovement(entity.ResultCode))
            {
                throw new InvalidOperationException("使用人或所在地點差異必須透過資產異動處理，不能直接標記完成。");
            }

            if (string.IsNullOrWhiteSpace(model.ResolutionNote))
            {
                throw new InvalidOperationException("請輸入差異處理說明。");
            }

            entity.IsDifferenceResolved = true;
            entity.ResolutionNote = model.ResolutionNote.Trim();
            entity.ResolutionMovementId = null;
            entity.ResolvedBy = userId;
            entity.ResolvedAt = DateTime.UtcNow;
            entity.AssetInventory!.UpdatedBy = userId;
            entity.AssetInventory.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<AssetInventoryMovementContextDto> GetDifferenceMovementContextAsync(
            int itemId,
            int assetId,
            CancellationToken cancellationToken = default)
        {
            var entity = await _db.AssetInventoryItems.AsNoTracking()
                .Include(x => x.AssetInventory)
                .FirstOrDefaultAsync(x => x.Id == itemId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的盤點項目。");

            EnsureDifferenceCanBeResolved(entity);

            if (entity.AssetId != assetId)
            {
                throw new InvalidOperationException("盤點差異與資產異動不是同一筆資產。");
            }

            if (!AssetInventoryResultCodes.RequiresMovement(entity.ResultCode))
            {
                throw new InvalidOperationException("此盤點差異不需要透過資產異動處理。");
            }

            EnsureMovementDifferenceTarget(entity);

            return new AssetInventoryMovementContextDto
            {
                AssetInventoryId = entity.AssetInventoryId,
                AssetId = entity.AssetId,
                ResultCode = entity.ResultCode!,
                RequiredMovementTypeCode = entity.ResultCode == AssetInventoryResultCodes.EmployeeMismatch
                    ? AssetMovementCodes.EmployeeTransfer
                    : AssetMovementCodes.LocationTransfer,
                ActualAssignedEmployeeId = entity.ActualAssignedEmployeeId,
                ActualAssetLocationId = entity.ActualAssetLocationId
            };
        }

        public async Task MarkDifferenceResolvedByMovementAsync(
            int itemId,
            int movementId,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var entity = await _db.AssetInventoryItems
                .Include(x => x.AssetInventory)
                .FirstOrDefaultAsync(x => x.Id == itemId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的盤點項目。");

            EnsureDifferenceCanBeResolved(entity);

            if (!AssetInventoryResultCodes.RequiresMovement(entity.ResultCode))
            {
                throw new InvalidOperationException("此盤點差異不需要透過資產異動處理。");
            }

            EnsureMovementDifferenceTarget(entity);

            var movement = await _db.AssetMovements.AsNoTracking()
                .Where(x => x.Id == movementId)
                .Select(x => new
                {
                    x.Id,
                    x.AssetId,
                    MovementTypeCode = x.MovementType!.Code,
                    x.ToAssignedEmployeeId,
                    x.ToAssetLocationId
                })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的資產異動紀錄。");

            if (movement.AssetId != entity.AssetId)
            {
                throw new InvalidOperationException("資產異動與盤點項目不是同一筆資產。");
            }

            if (entity.ResultCode == AssetInventoryResultCodes.EmployeeMismatch)
            {
                if (movement.MovementTypeCode != AssetMovementCodes.EmployeeTransfer
                    || movement.ToAssignedEmployeeId != entity.ActualAssignedEmployeeId)
                {
                    throw new InvalidOperationException("使用人差異必須以「使用人異動」更新到盤點記錄的實際使用人。");
                }
            }
            else if (entity.ResultCode == AssetInventoryResultCodes.LocationMismatch)
            {
                if (movement.MovementTypeCode != AssetMovementCodes.LocationTransfer
                    || movement.ToAssetLocationId != entity.ActualAssetLocationId)
                {
                    throw new InvalidOperationException("所在地點差異必須以「地點調撥」更新到盤點記錄的實際所在地點。");
                }
            }

            entity.IsDifferenceResolved = true;
            entity.ResolutionMovementId = movement.Id;
            entity.ResolutionNote = "已透過資產異動完成差異處理。";
            entity.ResolvedBy = userId;
            entity.ResolvedAt = DateTime.UtcNow;
            entity.AssetInventory!.UpdatedBy = userId;
            entity.AssetInventory.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task CompleteAsync(
            int inventoryId,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var entity = await _db.AssetInventories
                .FirstOrDefaultAsync(x => x.Id == inventoryId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的盤點作業。");

            if (string.Equals(entity.Status, AssetInventoryStatusCodes.Completed, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("此盤點作業已經結案。");
            }

            var totalCount = await _db.AssetInventoryItems.CountAsync(x => x.AssetInventoryId == inventoryId, cancellationToken);
            var pendingCount = await _db.AssetInventoryItems.CountAsync(x => x.AssetInventoryId == inventoryId && x.ResultCode == null, cancellationToken);
            var unresolvedDifferenceCount = await _db.AssetInventoryItems.CountAsync(
                x => x.AssetInventoryId == inventoryId
                     && x.ResultCode != null
                     && x.ResultCode != AssetInventoryResultCodes.Normal
                     && !x.IsDifferenceResolved,
                cancellationToken);

            if (totalCount == 0)
            {
                throw new InvalidOperationException("盤點作業沒有任何盤點項目，無法結案。");
            }

            if (pendingCount > 0)
            {
                throw new InvalidOperationException($"尚有 {pendingCount} 筆資產未盤點，無法結案。");
            }

            if (unresolvedDifferenceCount > 0)
            {
                throw new InvalidOperationException($"尚有 {unresolvedDifferenceCount} 筆盤點差異未處理，無法結案。");
            }

            entity.Status = AssetInventoryStatusCodes.Completed;
            entity.CompletedBy = userId;
            entity.CompletedAt = DateTime.UtcNow;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        private static void EnsureMovementDifferenceTarget(AssetInventoryItem entity)
        {
            if (string.Equals(entity.ResultCode, AssetInventoryResultCodes.EmployeeMismatch, StringComparison.OrdinalIgnoreCase)
                && !entity.ActualAssignedEmployeeId.HasValue)
            {
                throw new InvalidOperationException("盤點差異沒有記錄實際使用人，請先重新確認盤點結果。");
            }

            if (string.Equals(entity.ResultCode, AssetInventoryResultCodes.LocationMismatch, StringComparison.OrdinalIgnoreCase)
                && !entity.ActualAssetLocationId.HasValue)
            {
                throw new InvalidOperationException("盤點差異沒有記錄實際所在地點，請先重新確認盤點結果。");
            }
        }

        private static void EnsureDifferenceCanBeResolved(AssetInventoryItem entity)
        {
            if (entity.AssetInventory == null)
            {
                throw new InvalidOperationException("找不到盤點作業資料。");
            }

            if (string.Equals(entity.AssetInventory.Status, AssetInventoryStatusCodes.Completed, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("此盤點作業已結案，無法再處理差異。");
            }

            if (!AssetInventoryResultCodes.IsDifference(entity.ResultCode))
            {
                throw new InvalidOperationException("此盤點項目目前沒有差異需要處理。");
            }

            if (entity.IsDifferenceResolved)
            {
                throw new InvalidOperationException("此盤點差異已經處理完成。");
            }
        }

        private async Task<string> GetGeneralCategoryGroupCodeAsync(
            int? groupId,
            CancellationToken cancellationToken)
        {
            if (!groupId.HasValue)
            {
                throw new InvalidOperationException("請選擇資產群組。");
            }

            return await _db.CommonCodes.AsNoTracking()
                .Where(x => x.Id == groupId.Value
                            && x.CodeType == AssetCodeTypes.CategoryGroup
                            && x.CodeGroup == AssetDomainCodes.General
                            && x.IsActive)
                .Select(x => x.Code)
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("資產群組不存在或已停用。");
        }

        private async Task<bool> IsCategoryInDomainAsync(
            string assetDomainCode,
            int? groupId,
            int categoryId,
            CancellationToken cancellationToken)
        {
            if (assetDomainCode == AssetDomainCodes.It)
            {
                return await _db.CommonCodes.AsNoTracking()
                    .AnyAsync(x => x.Id == categoryId
                                   && x.CodeType == AssetCodeTypes.Category
                                   && x.CodeGroup == AssetDomainCodes.It
                                   && x.IsActive,
                        cancellationToken);
            }

            if (assetDomainCode != AssetDomainCodes.General || !groupId.HasValue)
            {
                return false;
            }

            return await (
                from category in _db.CommonCodes.AsNoTracking()
                join categoryGroup in _db.CommonCodes.AsNoTracking()
                    on category.CodeGroup equals categoryGroup.Code
                where category.Id == categoryId
                      && category.CodeType == AssetCodeTypes.Category
                      && category.IsActive
                      && categoryGroup.Id == groupId.Value
                      && categoryGroup.CodeType == AssetCodeTypes.CategoryGroup
                      && categoryGroup.CodeGroup == AssetDomainCodes.General
                      && categoryGroup.IsActive
                select category.Id)
                .AnyAsync(cancellationToken);
        }

        private static string? Normalize(string? value)
            => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
