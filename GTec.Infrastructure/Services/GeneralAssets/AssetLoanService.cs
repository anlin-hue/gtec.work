using System.Data;
using GTec.Application.Common.Models;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.GeneralAssets
{
    public class AssetLoanService : IAssetLoanService
    {
        private static readonly HashSet<string> ValidStatusCodes = new(StringComparer.OrdinalIgnoreCase)
        {
            AssetLoanStatusCodes.Borrowed,
            AssetLoanStatusCodes.Returned,
            AssetLoanStatusCodes.OverdueFilter
        };

        private readonly ApplicationDbContext _db;
        private readonly IAssetMovementService _assetMovementService;

        public AssetLoanService(
            ApplicationDbContext db,
            IAssetMovementService assetMovementService)
        {
            _db = db;
            _assetMovementService = assetMovementService;
        }

        public async Task<PagedResult<AssetLoanListItemDto>> GetPagedListAsync(
            AssetLoanListFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : Math.Min(filter.PageSize, 100);

            var today = DateTime.Today;
            var query = _db.AssetLoans.AsNoTracking().AsQueryable();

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
                    query = statusCode == AssetLoanStatusCodes.OverdueFilter
                        ? query.Where(x => x.StatusCode == AssetLoanStatusCodes.Borrowed && x.ExpectedReturnDate < today)
                        : query.Where(x => x.StatusCode == statusCode);
                }
            }

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    (x.Asset!.AssetNo != null && x.Asset.AssetNo.Contains(keyword)) ||
                    x.Asset.AssetName.Contains(keyword) ||
                    (x.Asset.ComputerName != null && x.Asset.ComputerName.Contains(keyword)) ||
                    x.BorrowerEmployee!.DisplayName.Contains(keyword) ||
                    (x.BorrowerEmployee.EmployeeNo != null && x.BorrowerEmployee.EmployeeNo.Contains(keyword)) ||
                    x.Purpose.Contains(keyword));
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var items = await query
                .OrderByDescending(x => x.StatusCode == AssetLoanStatusCodes.Borrowed)
                .ThenBy(x => x.StatusCode == AssetLoanStatusCodes.Borrowed ? x.ExpectedReturnDate : DateTime.MaxValue)
                .ThenByDescending(x => x.LoanDate)
                .ThenByDescending(x => x.Id)
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new AssetLoanListItemDto
                {
                    Id = x.Id,
                    AssetId = x.AssetId,
                    AssetDomainCode = x.Asset!.AssetDomainCode,
                    AssetNo = x.Asset.AssetNo ?? string.Empty,
                    AssetName = x.Asset.AssetName,
                    ComputerName = x.Asset.ComputerName,
                    StatusCode = x.StatusCode,
                    StatusName = x.StatusCode,
                    BorrowerEmployeeId = x.BorrowerEmployeeId,
                    BorrowerEmployeeName = x.BorrowerEmployee!.DisplayName,
                    BorrowerDepartmentCode = x.BorrowerEmployee.DepartmentId,
                    LoanDate = x.LoanDate,
                    ExpectedReturnDate = x.ExpectedReturnDate,
                    ReturnedDate = x.ReturnedDate,
                    Purpose = x.Purpose,
                    IsOverdue = x.StatusCode == AssetLoanStatusCodes.Borrowed && x.ExpectedReturnDate < today,
                    DaysOverdue = x.StatusCode == AssetLoanStatusCodes.Borrowed && x.ExpectedReturnDate < today
                        ? EF.Functions.DateDiffDay(x.ExpectedReturnDate, today)
                        : 0,
                    LoanedBy = x.LoanedBy,
                    LoanedAt = x.LoanedAt
                })
                .ToListAsync(cancellationToken);

            await PopulateListDisplayValuesAsync(items, cancellationToken);

            return new PagedResult<AssetLoanListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<IReadOnlyList<AssetLoanListItemDto>> GetListByAssetIdAsync(
            int assetId,
            CancellationToken cancellationToken = default)
        {
            var today = DateTime.Today;
            var items = await _db.AssetLoans.AsNoTracking()
                .Where(x => x.AssetId == assetId)
                .OrderByDescending(x => x.StatusCode == AssetLoanStatusCodes.Borrowed)
                .ThenByDescending(x => x.LoanDate)
                .ThenByDescending(x => x.Id)
                .Select(x => new AssetLoanListItemDto
                {
                    Id = x.Id,
                    AssetId = x.AssetId,
                    AssetDomainCode = x.Asset!.AssetDomainCode,
                    AssetNo = x.Asset.AssetNo ?? string.Empty,
                    AssetName = x.Asset.AssetName,
                    ComputerName = x.Asset.ComputerName,
                    StatusCode = x.StatusCode,
                    StatusName = x.StatusCode,
                    BorrowerEmployeeId = x.BorrowerEmployeeId,
                    BorrowerEmployeeName = x.BorrowerEmployee!.DisplayName,
                    BorrowerDepartmentCode = x.BorrowerEmployee.DepartmentId,
                    LoanDate = x.LoanDate,
                    ExpectedReturnDate = x.ExpectedReturnDate,
                    ReturnedDate = x.ReturnedDate,
                    Purpose = x.Purpose,
                    IsOverdue = x.StatusCode == AssetLoanStatusCodes.Borrowed && x.ExpectedReturnDate < today,
                    DaysOverdue = x.StatusCode == AssetLoanStatusCodes.Borrowed && x.ExpectedReturnDate < today
                        ? EF.Functions.DateDiffDay(x.ExpectedReturnDate, today)
                        : 0,
                    LoanedBy = x.LoanedBy,
                    LoanedAt = x.LoanedAt
                })
                .ToListAsync(cancellationToken);

            await PopulateListDisplayValuesAsync(items, cancellationToken);
            return items;
        }

        public async Task<AssetLoanDetailsDto?> GetDetailsAsync(int id, CancellationToken cancellationToken = default)
        {
            var today = DateTime.Today;
            var item = await _db.AssetLoans.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new AssetLoanDetailsDto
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
                    BorrowerEmployeeId = x.BorrowerEmployeeId,
                    BorrowerEmployeeName = x.BorrowerEmployee!.DisplayName,
                    BorrowerEmployeeNo = x.BorrowerEmployee.EmployeeNo,
                    BorrowerDepartmentCode = x.BorrowerEmployee.DepartmentId,
                    LoanDate = x.LoanDate,
                    ExpectedReturnDate = x.ExpectedReturnDate,
                    ReturnedDate = x.ReturnedDate,
                    Purpose = x.Purpose,
                    LoanRemarks = x.LoanRemarks,
                    ReturnCondition = x.ReturnCondition,
                    ReturnRemarks = x.ReturnRemarks,
                    IsOverdue = x.StatusCode == AssetLoanStatusCodes.Borrowed && x.ExpectedReturnDate < today,
                    DaysOverdue = x.StatusCode == AssetLoanStatusCodes.Borrowed && x.ExpectedReturnDate < today
                        ? EF.Functions.DateDiffDay(x.ExpectedReturnDate, today)
                        : 0,
                    LoanMovementId = x.LoanMovementId,
                    ReturnMovementId = x.ReturnMovementId,
                    LoanedBy = x.LoanedBy,
                    LoanedAt = x.LoanedAt,
                    ReturnedBy = x.ReturnedBy,
                    ReturnedAt = x.ReturnedAt
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (item == null)
            {
                return null;
            }

            item.StatusName = AssetLoanText.StatusName(item.StatusCode, item.IsOverdue);
            await PopulateAuditNamesAsync(item, cancellationToken);
            return item;
        }

        public async Task<AssetLoanCreateDto> GetForCreateAsync(int assetId, CancellationToken cancellationToken = default)
        {
            await EnsureAssetCanLoanAsync(assetId, cancellationToken);
            return new AssetLoanCreateDto
            {
                AssetId = assetId,
                LoanDate = DateTime.Today,
                ExpectedReturnDate = DateTime.Today.AddDays(7)
            };
        }

        public async Task<AssetLoanReturnDto> GetForReturnAsync(int id, CancellationToken cancellationToken = default)
        {
            var item = await _db.AssetLoans.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new { x.Id, x.StatusCode, x.LoanDate })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的借用單。");

            EnsureStatus(item.StatusCode, AssetLoanStatusCodes.Borrowed, "只有借用中的借用單可以歸還。");

            return new AssetLoanReturnDto
            {
                Id = item.Id,
                ReturnedDate = DateTime.Today < item.LoanDate ? item.LoanDate : DateTime.Today
            };
        }

        public async Task<AssetLookupOptionDto?> GetEmployeeOptionAsync(int employeeId, CancellationToken cancellationToken = default)
        {
            return await _db.Employees.AsNoTracking()
                .Where(x => x.Id == employeeId)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.EmployeeNo,
                    Name = x.DisplayName,
                    SecondaryText = x.Email
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<int> CreateAsync(
            AssetLoanCreateDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var loanDate = RequireWorkflowDate(model.LoanDate, "請選擇借出日期。");
            var expectedReturnDate = RequireWorkflowDate(model.ExpectedReturnDate, "請選擇預計歸還日。");
            EnsureNotFuture(loanDate, "借出日期不可晚於今天。");
            if (expectedReturnDate < loanDate)
            {
                throw new InvalidOperationException("預計歸還日不可早於借出日期。");
            }

            var borrowerEmployeeId = model.BorrowerEmployeeId
                ?? throw new InvalidOperationException("請選擇借用人。");
            var purpose = NormalizeRequired(model.Purpose, "請輸入借用用途。");
            var borrowerName = await GetValidBorrowerNameAsync(borrowerEmployeeId, cancellationToken);

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            await EnsureAssetCanLoanAsync(model.AssetId, cancellationToken);

            var movement = await BuildMovementAsync(
                model.AssetId,
                AssetMovementCodes.Issue,
                loanDate,
                borrowerEmployeeId,
                $"資產借出：{borrowerName}",
                BuildMovementRemarks(
                    $"借用用途：{purpose}",
                    $"預計歸還日：{expectedReturnDate:yyyy-MM-dd}",
                    NormalizeOptional(model.LoanRemarks) is { } remarks ? $"借出備註：{remarks}" : null),
                cancellationToken);
            var movementId = await _assetMovementService.CreateAsync(movement, userId, cancellationToken);

            var loan = new AssetLoan
            {
                AssetId = model.AssetId,
                BorrowerEmployeeId = borrowerEmployeeId,
                StatusCode = AssetLoanStatusCodes.Borrowed,
                LoanDate = loanDate,
                ExpectedReturnDate = expectedReturnDate,
                Purpose = purpose,
                LoanRemarks = NormalizeOptional(model.LoanRemarks),
                LoanMovementId = movementId,
                LoanedBy = userId,
                LoanedAt = DateTime.UtcNow
            };

            _db.AssetLoans.Add(loan);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return loan.Id;
        }

        public async Task ReturnAsync(
            AssetLoanReturnDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var returnedDate = RequireWorkflowDate(model.ReturnedDate, "請選擇實際歸還日。");
            EnsureNotFuture(returnedDate, "實際歸還日不可晚於今天。");
            var returnCondition = NormalizeRequired(model.ReturnCondition, "請輸入歸還狀況。");

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var loan = await _db.AssetLoans
                .FirstOrDefaultAsync(x => x.Id == model.Id, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的借用單。");

            EnsureStatus(loan.StatusCode, AssetLoanStatusCodes.Borrowed, "只有借用中的借用單可以歸還。");
            if (returnedDate < loan.LoanDate)
            {
                throw new InvalidOperationException($"實際歸還日不可早於借出日期（{loan.LoanDate:yyyy-MM-dd}）。");
            }

            var assetState = await _db.Assets.AsNoTracking()
                .Where(x => x.Id == loan.AssetId)
                .Select(x => new
                {
                    x.IsActive,
                    x.AssignedEmployeeId,
                    StatusCode = x.AssetStatus!.Code
                })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("找不到借用單所屬的資產資料。");

            if (!assetState.IsActive)
            {
                throw new InvalidOperationException("此資產資料已封存，無法執行歸還。");
            }

            if (!string.Equals(assetState.StatusCode, AssetStatusCodes.InUse, StringComparison.OrdinalIgnoreCase) ||
                assetState.AssignedEmployeeId != loan.BorrowerEmployeeId)
            {
                throw new InvalidOperationException("資產目前狀態或使用人與借用單不一致，請先檢查資產異動紀錄後再歸還。");
            }

            var movement = await BuildMovementAsync(
                loan.AssetId,
                AssetMovementCodes.Return,
                returnedDate,
                null,
                $"借用單 #{loan.Id}：歸還",
                BuildMovementRemarks(
                    $"借用人：{await GetBorrowerNameAsync(loan.BorrowerEmployeeId, cancellationToken)}",
                    $"歸還狀況：{returnCondition}",
                    NormalizeOptional(model.ReturnRemarks) is { } remarks ? $"歸還備註：{remarks}" : null),
                cancellationToken);
            var movementId = await _assetMovementService.CreateForLoanWorkflowAsync(movement, userId, cancellationToken);

            var now = DateTime.UtcNow;
            loan.StatusCode = AssetLoanStatusCodes.Returned;
            loan.ReturnedDate = returnedDate;
            loan.ReturnCondition = returnCondition;
            loan.ReturnRemarks = NormalizeOptional(model.ReturnRemarks);
            loan.ReturnMovementId = movementId;
            loan.ReturnedBy = userId;
            loan.ReturnedAt = now;
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        private async Task<AssetMovementEditDto> BuildMovementAsync(
            int assetId,
            string movementTypeCode,
            DateTime movementDate,
            int? assignedEmployeeId,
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
            model.ToAssignedEmployeeId = assignedEmployeeId;
            model.Reason = reason;
            model.Remarks = remarks;
            return model;
        }

        private async Task EnsureAssetCanLoanAsync(int assetId, CancellationToken cancellationToken)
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
                throw new InvalidOperationException("此資產資料已封存，無法建立借用單。");
            }

            if (!string.Equals(asset.StatusCode, AssetStatusCodes.Spare, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("只有備用資產可以建立借用單。");
            }

            var hasOpenLoan = await _db.AssetLoans.AsNoTracking()
                .AnyAsync(x => x.AssetId == assetId && x.StatusCode == AssetLoanStatusCodes.Borrowed, cancellationToken);
            if (hasOpenLoan)
            {
                throw new InvalidOperationException("此資產已有未歸還的借用單，無法重複借出。");
            }

            var hasOpenMaintenance = await _db.AssetMaintenances.AsNoTracking()
                .AnyAsync(x => x.AssetId == assetId &&
                               (x.StatusCode == AssetMaintenanceStatusCodes.Requested ||
                                x.StatusCode == AssetMaintenanceStatusCodes.InProgress),
                    cancellationToken);
            if (hasOpenMaintenance)
            {
                throw new InvalidOperationException("此資產已有未結束的維修單，無法借出。");
            }

            var hasOpenDisposal = await _db.AssetDisposals.AsNoTracking()
                .AnyAsync(x => x.AssetId == assetId && x.StatusCode == AssetDisposalStatusCodes.Requested, cancellationToken);
            if (hasOpenDisposal)
            {
                throw new InvalidOperationException("此資產已有待處理的報廢申請，無法借出。");
            }
        }

        private async Task<string> GetValidBorrowerNameAsync(int borrowerEmployeeId, CancellationToken cancellationToken)
        {
            var name = await _db.Employees.AsNoTracking()
                .Where(x => x.Id == borrowerEmployeeId && x.IsActive)
                .Select(x => x.DisplayName)
                .FirstOrDefaultAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new InvalidOperationException("借用人不存在或已停用，請重新選擇。");
            }

            return name;
        }

        private async Task<string> GetBorrowerNameAsync(int borrowerEmployeeId, CancellationToken cancellationToken)
        {
            var name = await _db.Employees.AsNoTracking()
                .Where(x => x.Id == borrowerEmployeeId)
                .Select(x => x.DisplayName)
                .FirstOrDefaultAsync(cancellationToken);

            return string.IsNullOrWhiteSpace(name) ? $"員工 #{borrowerEmployeeId}" : name;
        }

        private async Task PopulateListDisplayValuesAsync(
            IReadOnlyList<AssetLoanListItemDto> items,
            CancellationToken cancellationToken)
        {
            foreach (var item in items)
            {
                item.StatusName = AssetLoanText.StatusName(item.StatusCode, item.IsOverdue);
            }

            var employeeIds = items
                .Where(x => x.LoanedBy.HasValue && x.LoanedBy.Value > 0 && x.LoanedBy.Value <= int.MaxValue)
                .Select(x => (int)x.LoanedBy!.Value)
                .Distinct()
                .ToList();

            var names = await GetEmployeeNamesAsync(employeeIds, cancellationToken);
            foreach (var item in items)
            {
                item.LoanedByName = GetEmployeeName(item.LoanedBy, names);
            }
        }

        private async Task PopulateAuditNamesAsync(AssetLoanDetailsDto item, CancellationToken cancellationToken)
        {
            var employeeIds = new[] { item.LoanedBy, item.ReturnedBy }
                .Where(x => x.HasValue && x.Value > 0 && x.Value <= int.MaxValue)
                .Select(x => (int)x!.Value)
                .Distinct()
                .ToList();

            var names = await GetEmployeeNamesAsync(employeeIds, cancellationToken);
            item.LoanedByName = GetEmployeeName(item.LoanedBy, names);
            item.ReturnedByName = GetEmployeeName(item.ReturnedBy, names);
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
