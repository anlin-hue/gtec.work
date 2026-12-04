using System.Data;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.GeneralAssets
{
    public class AssetMovementService : IAssetMovementService
    {
        private readonly ApplicationDbContext _db;

        public AssetMovementService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<AssetMovementEditDto> GetForCreateAsync(int assetId, CancellationToken cancellationToken = default)
        {
            var asset = await _db.Assets.AsNoTracking()
                .Where(x => x.Id == assetId)
                .Select(x => new
                {
                    x.Id,
                    x.IsActive,
                    x.CompanyId,
                    x.DepartmentId,
                    x.AssignedEmployeeId,
                    x.AssetLocationId,
                    x.AssetStatusId,
                    AssetStatusCode = x.AssetStatus!.Code
                })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的資產資料。");

            if (!asset.IsActive)
            {
                throw new InvalidOperationException("此資產資料已封存，無法新增異動紀錄。");
            }

            if (string.Equals(asset.AssetStatusCode, AssetStatusCodes.Disposed, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("此資產已報廢，生命周期已結束，無法再新增異動紀錄。");
            }

            return new AssetMovementEditDto
            {
                AssetId = asset.Id,
                MovementDate = DateTime.Today,
                ToCompanyId = asset.CompanyId,
                ToDepartmentId = asset.DepartmentId,
                ToAssignedEmployeeId = asset.AssignedEmployeeId,
                ToAssetLocationId = asset.AssetLocationId,
                ToAssetStatusId = asset.AssetStatusId
            };
        }

        public async Task<IReadOnlyList<AssetMovementListItemDto>> GetListByAssetIdAsync(int assetId, CancellationToken cancellationToken = default)
        {
            var items = await _db.AssetMovements.AsNoTracking()
                .Where(x => x.AssetId == assetId)
                .OrderByDescending(x => x.MovementDate)
                .ThenByDescending(x => x.Id)
                .Select(x => new AssetMovementListItemDto
                {
                    Id = x.Id,
                    AssetId = x.AssetId,
                    MovementDate = x.MovementDate,
                    MovementTypeCode = x.MovementType!.Code,
                    MovementTypeName = x.MovementType.Name,
                    FromCompanyName = x.FromCompany!.CompanyName,
                    FromDepartmentName = x.FromDepartment != null ? x.FromDepartment.DepartmentName : null,
                    FromAssignedEmployeeName = x.FromAssignedEmployee != null ? x.FromAssignedEmployee.DisplayName : null,
                    FromAssetLocationName = x.FromAssetLocation != null ? x.FromAssetLocation.Name : null,
                    FromAssetStatusName = x.FromAssetStatus!.Name,
                    ToCompanyName = x.ToCompany!.CompanyName,
                    ToDepartmentName = x.ToDepartment != null ? x.ToDepartment.DepartmentName : null,
                    ToAssignedEmployeeName = x.ToAssignedEmployee != null ? x.ToAssignedEmployee.DisplayName : null,
                    ToAssetLocationName = x.ToAssetLocation != null ? x.ToAssetLocation.Name : null,
                    ToAssetStatusName = x.ToAssetStatus!.Name,
                    Reason = x.Reason,
                    Remarks = x.Remarks,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt
                })
                .ToListAsync(cancellationToken);

            var createdByIds = items
                .Where(x => x.CreatedBy.HasValue && x.CreatedBy.Value > 0 && x.CreatedBy.Value <= int.MaxValue)
                .Select(x => (int)x.CreatedBy!.Value)
                .Distinct()
                .ToList();

            if (createdByIds.Count > 0)
            {
                var employeeNames = await _db.Employees.AsNoTracking()
                    .Where(x => createdByIds.Contains(x.Id))
                    .ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);

                foreach (var item in items)
                {
                    if (item.CreatedBy.HasValue &&
                        item.CreatedBy.Value > 0 &&
                        item.CreatedBy.Value <= int.MaxValue &&
                        employeeNames.TryGetValue((int)item.CreatedBy.Value, out var employeeName))
                    {
                        item.CreatedByName = employeeName;
                    }
                }
            }

            return items;
        }

        public async Task<IReadOnlyList<AssetLookupOptionDto>> GetMovementTypeOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == AssetCodeTypes.MovementType && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Code)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.Code,
                    Name = x.Name,
                    SecondaryText = x.Description
                })
                .ToListAsync(cancellationToken);
        }

        public Task<int> CreateAsync(AssetMovementEditDto model, long? userId = null, CancellationToken cancellationToken = default)
            => CreateInternalAsync(model, userId, allowOpenLoanWorkflow: false, allowDisposalWorkflow: false, cancellationToken);

        public Task<int> CreateForLoanWorkflowAsync(AssetMovementEditDto model, long? userId = null, CancellationToken cancellationToken = default)
            => CreateInternalAsync(model, userId, allowOpenLoanWorkflow: true, allowDisposalWorkflow: false, cancellationToken);

        public Task<int> CreateForDisposalWorkflowAsync(AssetMovementEditDto model, long? userId = null, CancellationToken cancellationToken = default)
            => CreateInternalAsync(model, userId, allowOpenLoanWorkflow: false, allowDisposalWorkflow: true, cancellationToken);

        private async Task<int> CreateInternalAsync(
            AssetMovementEditDto model,
            long? userId,
            bool allowOpenLoanWorkflow,
            bool allowDisposalWorkflow,
            CancellationToken cancellationToken)
        {
            if (!model.MovementTypeId.HasValue)
            {
                throw new InvalidOperationException("請選擇異動類型。");
            }

            if (!model.MovementDate.HasValue)
            {
                throw new InvalidOperationException("請選擇異動日期。");
            }

            if (_db.Database.CurrentTransaction != null)
            {
                return await CreateCoreAsync(model, userId, allowOpenLoanWorkflow, allowDisposalWorkflow, cancellationToken);
            }

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            try
            {
                var movementId = await CreateCoreAsync(model, userId, allowOpenLoanWorkflow, allowDisposalWorkflow, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return movementId;
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }

        private async Task<int> CreateCoreAsync(
            AssetMovementEditDto model,
            long? userId,
            bool allowOpenLoanWorkflow,
            bool allowDisposalWorkflow,
            CancellationToken cancellationToken)
        {
            var asset = await _db.Assets
                .FirstOrDefaultAsync(x => x.Id == model.AssetId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的資產資料。");

            if (!asset.IsActive)
            {
                throw new InvalidOperationException("此資產資料已封存，無法新增異動紀錄。");
            }

            var movementDate = model.MovementDate.Value.Date;
            var latestMovementDate = await _db.AssetMovements.AsNoTracking()
                .Where(x => x.AssetId == asset.Id)
                .MaxAsync(x => (DateTime?)x.MovementDate, cancellationToken);

            if (latestMovementDate.HasValue && movementDate < latestMovementDate.Value.Date)
            {
                throw new InvalidOperationException($"異動日期不可早於最後一筆異動日期（{latestMovementDate.Value:yyyy-MM-dd}）。");
            }

            var movementType = await _db.CommonCodes.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == model.MovementTypeId.Value &&
                                          x.CodeType == AssetCodeTypes.MovementType &&
                                          x.IsActive, cancellationToken)
                ?? throw new InvalidOperationException("異動類型不存在或已停用，請重新選擇。");

            var currentStatus = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.Id == asset.AssetStatusId &&
                            x.CodeType == AssetCodeTypes.Status &&
                            x.IsActive)
                .Select(x => new { x.Code, x.Name })
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("資產目前狀態代碼不存在或已停用，無法執行異動。");

            if (!AssetMovementRules.IsAllowed(movementType.Code, currentStatus.Code))
            {
                throw new InvalidOperationException($"目前狀態為「{currentStatus.Name}」，不可執行「{movementType.Name}」異動。");
            }

            if (allowOpenLoanWorkflow && movementType.Code != AssetMovementCodes.Return)
            {
                throw new InvalidOperationException("借用流程僅可建立歸還異動。");
            }

            if (allowDisposalWorkflow && movementType.Code is not AssetMovementCodes.Retire and not AssetMovementCodes.Dispose)
            {
                throw new InvalidOperationException("報廢流程僅可建立待汰換或報廢異動。");
            }

            if (!allowDisposalWorkflow && movementType.Code == AssetMovementCodes.Dispose)
            {
                throw new InvalidOperationException("報廢異動請由「資產報廢管理」執行，以保留完整報廢申請與操作稽核紀錄。");
            }

            if (!allowDisposalWorkflow)
            {
                var hasOpenDisposal = await _db.AssetDisposals.AsNoTracking()
                    .AnyAsync(x => x.AssetId == asset.Id && x.StatusCode == AssetDisposalStatusCodes.Requested, cancellationToken);
                if (hasOpenDisposal)
                {
                    throw new InvalidOperationException("此資產有待處理的報廢申請，請先完成或取消報廢流程後再執行其他資產異動。");
                }
            }

            if (!allowOpenLoanWorkflow &&
                (movementType.Code is AssetMovementCodes.Return or AssetMovementCodes.EmployeeTransfer or AssetMovementCodes.Retire or AssetMovementCodes.Dispose))
            {
                var hasOpenLoan = await _db.AssetLoans.AsNoTracking()
                    .AnyAsync(x => x.AssetId == asset.Id && x.StatusCode == AssetLoanStatusCodes.Borrowed, cancellationToken);
                if (hasOpenLoan)
                {
                    throw new InvalidOperationException("此資產有未歸還的借用單，請先從資產借用管理完成歸還，避免借用紀錄與資產狀態不同步。");
                }
            }

            var toCompanyId = model.ToCompanyId;
            var toDepartmentId = model.ToDepartmentId;
            var toAssignedEmployeeId = model.ToAssignedEmployeeId;
            var toAssetLocationId = model.ToAssetLocationId;
            var toAssetStatusId = model.ToAssetStatusId;

            switch (movementType.Code)
            {
                case AssetMovementCodes.Issue:
                    toAssetStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, AssetStatusCodes.InUse, cancellationToken);
                    if (!toAssignedEmployeeId.HasValue
                        && !string.Equals(asset.AssetDomainCode, AssetDomainCodes.General, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException("領用異動必須選擇異動後使用人。");
                    }
                    break;

                case AssetMovementCodes.Return:
                    toAssignedEmployeeId = null;
                    toAssetStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, AssetStatusCodes.Spare, cancellationToken);
                    break;

                case AssetMovementCodes.EmployeeTransfer:
                    if (!toAssignedEmployeeId.HasValue)
                    {
                        throw new InvalidOperationException("使用人異動必須選擇異動後使用人。");
                    }
                    if (toAssignedEmployeeId == asset.AssignedEmployeeId)
                    {
                        throw new InvalidOperationException("異動後使用人與目前使用人相同，請重新選擇。");
                    }
                    toAssetStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, AssetStatusCodes.InUse, cancellationToken);
                    break;

                case AssetMovementCodes.DepartmentTransfer:
                    toAssetStatusId = asset.AssetStatusId;
                    if (toCompanyId == asset.CompanyId && toDepartmentId == asset.DepartmentId)
                    {
                        throw new InvalidOperationException("異動後公司與部門沒有變更。");
                    }
                    break;

                case AssetMovementCodes.LocationTransfer:
                    toAssetStatusId = asset.AssetStatusId;
                    if (toAssetLocationId == asset.AssetLocationId)
                    {
                        throw new InvalidOperationException("異動後地點與目前地點相同，請重新選擇。");
                    }
                    break;

                case AssetMovementCodes.SendRepair:
                    toAssetStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, AssetStatusCodes.Repair, cancellationToken);
                    break;

                case AssetMovementCodes.RepairComplete:
                    if (string.Equals(asset.AssetDomainCode, AssetDomainCodes.General, StringComparison.OrdinalIgnoreCase))
                    {
                        toAssetStatusId = await GetGeneralRepairReturnStatusIdAsync(
                            asset.Id,
                            toAssignedEmployeeId,
                            cancellationToken);
                    }
                    else
                    {
                        toAssetStatusId = await GetRequiredCodeIdAsync(
                            AssetCodeTypes.Status,
                            toAssignedEmployeeId.HasValue ? AssetStatusCodes.InUse : AssetStatusCodes.Spare,
                            cancellationToken);
                    }
                    break;

                case AssetMovementCodes.Retire:
                    toAssetStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, AssetStatusCodes.Retired, cancellationToken);
                    break;

                case AssetMovementCodes.Dispose:
                    toAssignedEmployeeId = null;
                    toAssetStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, AssetStatusCodes.Disposed, cancellationToken);
                    break;

                default:
                    throw new InvalidOperationException($"不支援的資產異動類型「{movementType.Code}」。");
            }

            await ValidateDestinationAsync(
                toCompanyId,
                toDepartmentId,
                toAssignedEmployeeId,
                toAssetLocationId,
                toAssetStatusId,
                cancellationToken);

            var hasStateChange = asset.CompanyId != toCompanyId!.Value ||
                                 asset.DepartmentId != toDepartmentId ||
                                 asset.AssignedEmployeeId != toAssignedEmployeeId ||
                                 asset.AssetLocationId != toAssetLocationId ||
                                 asset.AssetStatusId != toAssetStatusId!.Value;

            if (!hasStateChange)
            {
                throw new InvalidOperationException("異動前後的管理狀態完全相同，請至少變更一個欄位。");
            }

            var now = DateTime.UtcNow;
            var movement = new AssetMovement
            {
                AssetId = asset.Id,
                MovementTypeId = movementType.Id,
                MovementDate = movementDate,
                FromCompanyId = asset.CompanyId,
                FromDepartmentId = asset.DepartmentId,
                FromAssignedEmployeeId = asset.AssignedEmployeeId,
                FromAssetLocationId = asset.AssetLocationId,
                FromAssetStatusId = asset.AssetStatusId,
                ToCompanyId = toCompanyId.Value,
                ToDepartmentId = toDepartmentId,
                ToAssignedEmployeeId = toAssignedEmployeeId,
                ToAssetLocationId = toAssetLocationId,
                ToAssetStatusId = toAssetStatusId.Value,
                Reason = NormalizeRequired(model.Reason, "請輸入異動原因。"),
                Remarks = NormalizeOptional(model.Remarks),
                CreatedBy = userId,
                CreatedAt = now
            };

            _db.AssetMovements.Add(movement);

            asset.CompanyId = movement.ToCompanyId;
            asset.DepartmentId = movement.ToDepartmentId;
            asset.AssignedEmployeeId = movement.ToAssignedEmployeeId;
            asset.AssetLocationId = movement.ToAssetLocationId;
            asset.AssetStatusId = movement.ToAssetStatusId;
            asset.UpdatedBy = userId;
            asset.UpdatedAt = now;

            await _db.SaveChangesAsync(cancellationToken);
            return movement.Id;
        }


        private async Task<int> GetGeneralRepairReturnStatusIdAsync(
            int assetId,
            int? assignedEmployeeId,
            CancellationToken cancellationToken)
        {
            var repairSourceStatus = await _db.AssetMovements.AsNoTracking()
                .Where(x => x.AssetId == assetId
                            && x.MovementType!.Code == AssetMovementCodes.SendRepair)
                .OrderByDescending(x => x.MovementDate)
                .ThenByDescending(x => x.Id)
                .Select(x => new
                {
                    x.FromAssetStatusId,
                    FromAssetStatusCode = x.FromAssetStatus!.Code
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (repairSourceStatus != null
                && repairSourceStatus.FromAssetStatusCode is AssetStatusCodes.InUse or AssetStatusCodes.Spare)
            {
                return repairSourceStatus.FromAssetStatusId;
            }

            return await GetRequiredCodeIdAsync(
                AssetCodeTypes.Status,
                assignedEmployeeId.HasValue ? AssetStatusCodes.InUse : AssetStatusCodes.Spare,
                cancellationToken);
        }

        private async Task ValidateDestinationAsync(
            int? companyId,
            int? departmentId,
            int? assignedEmployeeId,
            int? assetLocationId,
            int? assetStatusId,
            CancellationToken cancellationToken)
        {
            if (!companyId.HasValue || !await _db.Companies.AnyAsync(x => x.Id == companyId.Value && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("異動後公司不存在或已停用，請重新選擇。");
            }

            if (departmentId.HasValue)
            {
                var departmentValid = await _db.Departments.AnyAsync(
                    x => x.Id == departmentId.Value && x.CompanyId == companyId.Value && x.IsActive,
                    cancellationToken);
                if (!departmentValid)
                {
                    throw new InvalidOperationException("異動後部門不存在、已停用，或不屬於所選公司。");
                }
            }

            if (assignedEmployeeId.HasValue &&
                !await _db.Employees.AnyAsync(x => x.Id == assignedEmployeeId.Value && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("異動後使用人不存在或已停用，請重新選擇。");
            }

            await EnsureCodeAsync(assetStatusId, AssetCodeTypes.Status, "異動後狀態", true, cancellationToken);
            await EnsureCodeAsync(assetLocationId, AssetCodeTypes.Location, "異動後地點", false, cancellationToken);
        }

        private async Task<int> GetRequiredCodeIdAsync(string codeType, string code, CancellationToken cancellationToken)
        {
            var id = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == codeType && x.Code == code && x.IsActive)
                .Select(x => (int?)x.Id)
                .FirstOrDefaultAsync(cancellationToken);

            return id ?? throw new InvalidOperationException($"必要的系統代碼「{codeType}/{code}」不存在或已停用。");
        }

        private async Task EnsureCodeAsync(int? id, string codeType, string fieldName, bool required, CancellationToken cancellationToken)
        {
            if (!id.HasValue)
            {
                if (required)
                {
                    throw new InvalidOperationException($"請選擇{fieldName}。");
                }
                return;
            }

            var valid = await _db.CommonCodes.AnyAsync(
                x => x.Id == id.Value && x.CodeType == codeType && x.IsActive,
                cancellationToken);
            if (!valid)
            {
                throw new InvalidOperationException($"{fieldName}代碼不存在或已停用，請重新選擇。");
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
