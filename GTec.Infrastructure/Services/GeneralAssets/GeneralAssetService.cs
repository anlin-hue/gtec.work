using System.Data;
using GTec.Application.Common.Models;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.GeneralAssets
{
    /// <summary>
    /// 總務資產（GENERAL）主檔服務。與電腦資產共用 asset.Asset、附件、異動與盤點資料模型，
    /// 僅隔離資產領域與資產類別。
    /// </summary>
    public class GeneralAssetService : IGeneralAssetService
    {
        private readonly ApplicationDbContext _db;

        public GeneralAssetService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<AssetListItemDto>> GetPagedListAsync(
            AssetListFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : Math.Min(filter.PageSize, 100);

            var query = _db.Assets.AsNoTracking()
                .Where(x => x.AssetDomainCode == AssetDomainCodes.General)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    (x.AssetNo != null && x.AssetNo.Contains(keyword)) ||
                    x.AssetName.Contains(keyword) ||
                    (x.Brand != null && x.Brand.Contains(keyword)) ||
                    (x.Model != null && x.Model.Contains(keyword)) ||
                    (x.SerialNo != null && x.SerialNo.Contains(keyword)) ||
                    (x.Project != null && (x.Project.ProjectNo.Contains(keyword) || x.Project.ProjectNameCN.Contains(keyword))) ||
                    (x.AssignedEmployee != null && x.AssignedEmployee.DisplayName.Contains(keyword)));
            }

            if (filter.CompanyId.HasValue)
            {
                query = query.Where(x => x.CompanyId == filter.CompanyId.Value);
            }

            if (filter.ProjectId.HasValue)
            {
                query = query.Where(x => x.ProjectId == filter.ProjectId.Value);
            }

            if (filter.DepartmentId.HasValue)
            {
                query = query.Where(x => x.DepartmentId == filter.DepartmentId.Value);
            }

            if (filter.AssetCategoryGroupId.HasValue)
            {
                var groupCode = await _db.CommonCodes.AsNoTracking()
                    .Where(x => x.Id == filter.AssetCategoryGroupId.Value
                                && x.CodeType == AssetCodeTypes.CategoryGroup
                                && x.CodeGroup == AssetDomainCodes.General
                                && x.IsActive)
                    .Select(x => x.Code)
                    .SingleOrDefaultAsync(cancellationToken);

                query = string.IsNullOrWhiteSpace(groupCode)
                    ? query.Where(x => false)
                    : query.Where(x => x.AssetCategory!.CodeGroup == groupCode);
            }

            if (filter.AssetCategoryId.HasValue)
            {
                query = query.Where(x => x.AssetCategoryId == filter.AssetCategoryId.Value);
            }

            if (filter.AssetStatusId.HasValue)
            {
                query = query.Where(x => x.AssetStatusId == filter.AssetStatusId.Value);
            }

            if (filter.AssetLocationId.HasValue)
            {
                query = query.Where(x => x.AssetLocationId == filter.AssetLocationId.Value);
            }

            if (filter.AssignedEmployeeId.HasValue)
            {
                query = query.Where(x => x.AssignedEmployeeId == filter.AssignedEmployeeId.Value);
            }

            query = filter.IsActive.HasValue
                ? query.Where(x => x.IsActive == filter.IsActive.Value)
                : query.Where(x => x.IsActive);

            var totalCount = await query.CountAsync(cancellationToken);
            var sortField = (filter.SortField ?? "AssetNo").Trim();
            var isDescending = string.Equals(filter.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);

            query = sortField switch
            {
                "AssetName" => isDescending ? query.OrderByDescending(x => x.AssetName) : query.OrderBy(x => x.AssetName),
                "AssetCategory" => isDescending
                    ? query.OrderByDescending(x => x.AssetCategory!.SortOrder).ThenByDescending(x => x.AssetCategory!.Name)
                    : query.OrderBy(x => x.AssetCategory!.SortOrder).ThenBy(x => x.AssetCategory!.Name),
                "AssetStatus" => isDescending
                    ? query.OrderByDescending(x => x.AssetStatus!.SortOrder).ThenByDescending(x => x.AssetStatus!.Name)
                    : query.OrderBy(x => x.AssetStatus!.SortOrder).ThenBy(x => x.AssetStatus!.Name),
                "Company" => isDescending ? query.OrderByDescending(x => x.Company!.CompanyName) : query.OrderBy(x => x.Company!.CompanyName),
                "Project" => isDescending ? query.OrderByDescending(x => x.Project!.ProjectNo) : query.OrderBy(x => x.Project!.ProjectNo),
                "AssignedEmployee" => isDescending ? query.OrderByDescending(x => x.AssignedEmployee!.DisplayName) : query.OrderBy(x => x.AssignedEmployee!.DisplayName),
                "SerialNo" => isDescending ? query.OrderByDescending(x => x.SerialNo) : query.OrderBy(x => x.SerialNo),
                _ => isDescending
                    ? query.OrderByDescending(x => x.AssetNo).ThenByDescending(x => x.Id)
                    : query.OrderBy(x => x.AssetNo == null).ThenBy(x => x.AssetNo).ThenBy(x => x.Id)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new AssetListItemDto
                {
                    Id = x.Id,
                    AssetNo = x.AssetNo,
                    AssetName = x.AssetName,
                    ComputerName = null,
                    Brand = x.Brand,
                    Model = x.Model,
                    SerialNo = x.SerialNo,
                    AssetCategoryCode = x.AssetCategory!.Code,
                    AssetCategoryGroupCode = x.AssetCategory.CodeGroup ?? string.Empty,
                    AssetCategoryName = x.AssetCategory.Name,
                    AssetStatusName = x.AssetStatus!.Name,
                    CompanyName = x.Company!.CompanyName,
                    ProjectNo = x.Project != null ? x.Project.ProjectNo : null,
                    ProjectName = x.Project != null ? x.Project.ProjectNameCN : null,
                    DepartmentName = x.Department != null ? x.Department.DepartmentName : null,
                    AssignedEmployeeName = x.AssignedEmployee != null ? x.AssignedEmployee.DisplayName : null,
                    AssetLocationName = x.AssetLocation != null ? x.AssetLocation.Name : null,
                    IsActive = x.IsActive
                })
                .ToListAsync(cancellationToken);

            var groupNames = await GetGeneralCategoryGroupNamesAsync(
                items.Select(x => x.AssetCategoryGroupCode),
                cancellationToken);

            foreach (var item in items)
            {
                item.AssetCategoryGroupName = groupNames.GetValueOrDefault(item.AssetCategoryGroupCode) ?? "-";
            }

            return new PagedResult<AssetListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<AssetDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            var dto = await _db.Assets.AsNoTracking()
                .Where(x => x.Id == id && x.AssetDomainCode == AssetDomainCodes.General)
                .Select(x => new AssetDto
                {
                    Id = x.Id,
                    AssetDomainCode = x.AssetDomainCode,
                    AssetNo = x.AssetNo,
                    AssetName = x.AssetName,
                    ComputerName = null,
                    AssetCategoryId = x.AssetCategoryId,
                    AssetCategoryCode = x.AssetCategory!.Code,
                    AssetCategoryGroupCode = x.AssetCategory.CodeGroup ?? string.Empty,
                    AssetCategoryName = x.AssetCategory.Name,
                    AssetStatusId = x.AssetStatusId,
                    AssetStatusCode = x.AssetStatus!.Code,
                    AssetStatusName = x.AssetStatus!.Name,
                    AssetLocationId = x.AssetLocationId,
                    AssetLocationName = x.AssetLocation != null ? x.AssetLocation.Name : null,
                    CompanyId = x.CompanyId,
                    CompanyName = x.Company!.CompanyName,
                    ProjectId = x.ProjectId,
                    ProjectNo = x.Project != null ? x.Project.ProjectNo : null,
                    ProjectName = x.Project != null ? x.Project.ProjectNameCN : null,
                    DepartmentId = x.DepartmentId,
                    DepartmentName = x.Department != null ? x.Department.DepartmentName : null,
                    AssignedEmployeeId = x.AssignedEmployeeId,
                    AssignedEmployeeName = x.AssignedEmployee != null ? x.AssignedEmployee.DisplayName : null,
                    AssignedEmployeeEmail = x.AssignedEmployee != null ? x.AssignedEmployee.Email : null,
                    VendorId = x.VendorId,
                    VendorName = x.Vendor != null ? x.Vendor.VendorName : null,
                    Brand = x.Brand,
                    Model = x.Model,
                    SerialNo = x.SerialNo,
                    InvoiceNo = x.InvoiceNo,
                    PurchaseRequestNo = x.PurchaseRequestNo,
                    PurchaseDate = x.PurchaseDate,
                    WarrantyEndDate = x.WarrantyEndDate,
                    Purpose = x.Purpose,
                    Remarks = x.Remarks,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (dto != null)
            {
                dto.AssetDomainName = AssetDomainText.Name(dto.AssetDomainCode);
                var group = await GetGeneralCategoryGroupByCodeAsync(dto.AssetCategoryGroupCode, cancellationToken);
                dto.AssetCategoryGroupId = group?.Id;
                dto.AssetCategoryGroupName = group?.Name ?? "-";
            }

            return dto;
        }

        public async Task<AssetEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var model = await _db.Assets.AsNoTracking()
                .Where(x => x.Id == id && x.AssetDomainCode == AssetDomainCodes.General)
                .Select(x => new AssetEditDto
                {
                    Id = x.Id,
                    AssetNo = x.AssetNo,
                    AssetName = x.AssetName,
                    ComputerName = null,
                    AssetCategoryId = x.AssetCategoryId,
                    AssetStatusId = x.AssetStatusId,
                    AssetLocationId = x.AssetLocationId,
                    CompanyId = x.CompanyId,
                    ProjectId = x.ProjectId,
                    DepartmentId = x.DepartmentId,
                    AssignedEmployeeId = x.AssignedEmployeeId,
                    VendorId = x.VendorId,
                    Brand = x.Brand,
                    Model = x.Model,
                    SerialNo = x.SerialNo,
                    InvoiceNo = x.InvoiceNo,
                    PurchaseRequestNo = x.PurchaseRequestNo,
                    PurchaseDate = x.PurchaseDate,
                    WarrantyEndDate = x.WarrantyEndDate,
                    Purpose = x.Purpose,
                    Remarks = x.Remarks,
                    IsActive = x.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (model == null)
            {
                throw new KeyNotFoundException("找不到指定的總務資產資料。");
            }

            model.AssetCategoryGroupId = await GetGeneralCategoryGroupIdByCategoryIdAsync(
                model.AssetCategoryId,
                cancellationToken);
            return model;
        }

        public async Task<AssetEditDto> GetForCopyCreateAsync(int id, CancellationToken cancellationToken = default)
        {
            var model = await GetForEditAsync(id, cancellationToken);
            var sourceStatusCode = await _db.Assets.AsNoTracking()
                .Where(x => x.Id == id && x.AssetDomainCode == AssetDomainCodes.General)
                .Select(x => x.AssetStatus!.Code)
                .SingleAsync(cancellationToken);

            model.Id = null;
            model.AssetNo = null;
            model.AutoNumber = true;
            model.ComputerName = null;
            model.SerialNo = null;
            model.AssetStatusId = await GetRequiredCodeIdAsync(
                AssetCodeTypes.Status,
                sourceStatusCode is AssetStatusCodes.InUse or AssetStatusCodes.Spare
                    ? sourceStatusCode
                    : AssetStatusCodes.InUse,
                cancellationToken);
            model.IsActive = true;

            return model;
        }

        public async Task<AssetEditOptionsDto> GetEditOptionsAsync(CancellationToken cancellationToken = default)
        {
            var companies = await _db.Companies.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.CompanyCode)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.CompanyCode,
                    Name = x.CompanyName
                })
                .ToListAsync(cancellationToken);

            var projects = await _db.Projects.AsNoTracking()
                .OrderByDescending(x => x.IsActive)
                .ThenByDescending(x => x.ProjectNo)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.ProjectNo,
                    Name = x.ProjectNameCN,
                    SecondaryText = x.ProjectStageCode
                })
                .ToListAsync(cancellationToken);

            var departments = await _db.Departments.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.DepartmentCode)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    ParentId = x.CompanyId,
                    Code = x.DepartmentCode,
                    Name = x.DepartmentName
                })
                .ToListAsync(cancellationToken);

            var employees = await _db.Employees.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.DisplayName)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.EmployeeNo,
                    Name = x.DisplayName,
                    SecondaryText = x.Email
                })
                .ToListAsync(cancellationToken);

            var vendors = await _db.Vendors.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.VendorName)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.VendorCode,
                    Name = x.VendorName
                })
                .ToListAsync(cancellationToken);

            var codes = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.IsActive &&
                            (x.CodeType == AssetCodeTypes.CategoryGroup ||
                             x.CodeType == AssetCodeTypes.Category ||
                             x.CodeType == AssetCodeTypes.Status ||
                             x.CodeType == AssetCodeTypes.Location))
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Code)
                .Select(x => new
                {
                    x.Id,
                    x.CodeType,
                    x.CodeGroup,
                    x.Code,
                    x.Name,
                    x.SortOrder
                })
                .ToListAsync(cancellationToken);

            var categoryGroups = codes
                .Where(x => x.CodeType == AssetCodeTypes.CategoryGroup
                            && x.CodeGroup == AssetDomainCodes.General)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Code)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.Code,
                    Name = x.Name
                })
                .ToList();

            var groupByCode = categoryGroups
                .Where(x => !string.IsNullOrWhiteSpace(x.Code))
                .ToDictionary(x => x.Code!, x => x, StringComparer.OrdinalIgnoreCase);

            var categories = codes
                .Where(x => x.CodeType == AssetCodeTypes.Category
                            && !string.IsNullOrWhiteSpace(x.CodeGroup)
                            && groupByCode.ContainsKey(x.CodeGroup!))
                .OrderBy(x => groupByCode[x.CodeGroup!].Name)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.Code)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    ParentId = groupByCode[x.CodeGroup!].Id,
                    Code = x.Code,
                    Name = x.Name,
                    SecondaryText = groupByCode[x.CodeGroup!].Name
                })
                .ToList();

            IReadOnlyList<AssetLookupOptionDto> CodeOptions(string codeType) => codes
                .Where(x => x.CodeType == codeType)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Code)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.Code,
                    Name = x.Name
                })
                .ToList();

            return new AssetEditOptionsDto
            {
                Companies = companies,
                Projects = projects,
                Departments = departments,
                Employees = employees,
                Vendors = vendors,
                CategoryGroups = categoryGroups,
                Categories = categories,
                Statuses = CodeOptions(AssetCodeTypes.Status),
                Locations = CodeOptions(AssetCodeTypes.Location)
            };
        }

        public async Task<IReadOnlyList<AssetLookupOptionDto>> SearchProjectLookupOptionsAsync(
            string? keyword,
            int take = 20,
            CancellationToken cancellationToken = default)
        {
            var normalizedKeyword = keyword?.Trim();
            if (string.IsNullOrWhiteSpace(normalizedKeyword))
            {
                return Array.Empty<AssetLookupOptionDto>();
            }

            var limit = Math.Clamp(take, 1, 100);
            return await _db.Projects.AsNoTracking()
                .Where(x => x.ProjectNo.Contains(normalizedKeyword)
                            || x.ProjectNameCN.Contains(normalizedKeyword)
                            || (x.ProjectNameEN != null && x.ProjectNameEN.Contains(normalizedKeyword)))
                .OrderByDescending(x => x.IsActive)
                .ThenByDescending(x => x.ProjectNo)
                .Take(limit)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.ProjectNo,
                    Name = x.ProjectNameCN,
                    SecondaryText = x.IsActive ? "啟用中" : "已停用"
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<AssetNumberResultDto> GenerateNumberAsync(
            int companyId,
            int assetCategoryId,
            DateTime? purchaseDate = null,
            CancellationToken cancellationToken = default)
        {
            var companyCode = await _db.Companies.AsNoTracking()
                .Where(x => x.Id == companyId && x.IsActive)
                .Select(x => x.CompanyCode)
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("所屬公司不存在或已停用，請重新選擇。");

            if (!AssetNumberingRules.TryGetCompanyPrefix(companyCode, out var companyPrefix))
            {
                throw new InvalidOperationException($"公司「{companyCode}」尚未設定資產取號前綴。");
            }

            var categoryCode = await GetAssetCategoryCodeAsync(assetCategoryId, cancellationToken);
            if (!AssetNumberingRules.TryGetCategoryPrefix(categoryCode, out var categoryPrefix))
            {
                throw new InvalidOperationException($"資產類別「{categoryCode}」尚未設定取號代碼。");
            }

            var effectiveDate = purchaseDate?.Date ?? DateTime.UtcNow.AddHours(8).Date;
            var year = effectiveDate.Year;
            var yearText = (year % 100).ToString("D2");
            var monthCode = AssetNumberingRules.GetMonthCode(effectiveDate.Month);
            var numberPrefix = $"{companyPrefix}-{categoryPrefix}-{yearText}";

            var existingNumbers = await _db.Assets.AsNoTracking()
                .Where(x => x.CompanyId == companyId &&
                            x.AssetCategoryId == assetCategoryId &&
                            x.AssetNo != null &&
                            x.AssetNo.StartsWith(numberPrefix))
                .Select(x => x.AssetNo!)
                .ToListAsync(cancellationToken);

            var existingMax = existingNumbers
                .Select(x => ExtractSequence(x, numberPrefix))
                .Where(x => x is > 0 and <= 999)
                .DefaultIfEmpty(0)
                .Max();
            var storedMax = await _db.AssetNumberSequences.AsNoTracking()
                .Where(x => x.CompanyId == companyId && x.AssetCategoryId == assetCategoryId && x.Year == year)
                .Select(x => (int?)x.LastSequence).SingleOrDefaultAsync(cancellationToken) ?? 0;
            var nextSequence = checked(Math.Max(existingMax, storedMax) + 1);
            if (nextSequence > 999)
            {
                throw new InvalidOperationException($"{companyCode}／{categoryCode}／{year} 年的資產流水號已超過 999。");
            }

            var assetNo = $"{numberPrefix}{monthCode}-{nextSequence:D3}";

            return new AssetNumberResultDto
            {
                AssetNo = assetNo,
                ComputerName = null
            };
        }

        public async Task<int> CreateAsync(
            AssetEditDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            try
            {
            await GTec.Infrastructure.Services.Common.NumberingCommitLock.AcquireAsync(_db, "Asset", cancellationToken);
            var allocationDate = model.PurchaseDate?.Date ?? DateTime.UtcNow.AddHours(8).Date;
            if (model.AutoNumber)
            {
                if (!model.CompanyId.HasValue || !model.AssetCategoryId.HasValue)
                    throw new InvalidOperationException("Please select company and asset category.");
                var finalNumber = await GenerateNumberAsync(model.CompanyId.Value, model.AssetCategoryId.Value, allocationDate, cancellationToken);
                model.AssetNo = finalNumber.AssetNo;
                model.ComputerName = finalNumber.ComputerName;
            }
            await ValidateAsync(model, cancellationToken);

            var entity = new Asset
            {
                AssetDomainCode = AssetDomainCodes.General,
                AssetNo = NormalizeOptional(model.AssetNo),
                AssetName = NormalizeRequired(model.AssetName),
                ComputerName = null,
                AssetCategoryId = model.AssetCategoryId!.Value,
                AssetStatusId = model.AssetStatusId!.Value,
                AssetLocationId = model.AssetLocationId,
                CompanyId = model.CompanyId!.Value,
                ProjectId = model.ProjectId,
                DepartmentId = model.DepartmentId,
                AssignedEmployeeId = model.AssignedEmployeeId,
                VendorId = model.VendorId,
                Brand = NormalizeOptional(model.Brand),
                Model = NormalizeOptional(model.Model),
                SerialNo = NormalizeOptional(model.SerialNo),
                InvoiceNo = NormalizeOptional(model.InvoiceNo),
                PurchaseRequestNo = NormalizeOptional(model.PurchaseRequestNo),
                PurchaseDate = model.PurchaseDate?.Date,
                WarrantyEndDate = model.WarrantyEndDate?.Date,
                Purpose = NormalizeOptional(model.Purpose),
                Remarks = NormalizeOptional(model.Remarks),
                IsActive = model.IsActive,
                CreatedBy = userId,
                CreatedAt = DateTime.UtcNow
            };

            await SynchronizeNumberSequenceAsync(entity, cancellationToken, model.AutoNumber ? allocationDate : null);
            _db.Assets.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return entity.Id;
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _db.ChangeTracker.Clear();
                throw;
            }
        }

        private async Task SynchronizeNumberSequenceAsync(Asset entity, CancellationToken cancellationToken, DateTime? allocationDate = null)
        {
            if (string.IsNullOrWhiteSpace(entity.AssetNo) || (!entity.PurchaseDate.HasValue && !allocationDate.HasValue))
            {
                return;
            }

            var companyCode = await _db.Companies.AsNoTracking()
                .Where(x => x.Id == entity.CompanyId)
                .Select(x => x.CompanyCode)
                .SingleAsync(cancellationToken);
            var categoryCode = await GetAssetCategoryCodeAsync(entity.AssetCategoryId, cancellationToken);
            if (!AssetNumberingRules.TryGetCompanyPrefix(companyCode, out var companyPrefix) ||
                !AssetNumberingRules.TryGetCategoryPrefix(categoryCode, out var categoryPrefix))
            {
                return;
            }

            var year = entity.PurchaseDate?.Year ?? allocationDate!.Value.Year;
            var numberPrefix = $"{companyPrefix}-{categoryPrefix}-{year % 100:D2}";
            var sequenceValue = ExtractSequence(entity.AssetNo, numberPrefix);
            if (sequenceValue <= 0)
            {
                return;
            }

            var sequence = await _db.AssetNumberSequences.SingleOrDefaultAsync(
                x => x.CompanyId == entity.CompanyId &&
                     x.AssetCategoryId == entity.AssetCategoryId &&
                     x.Year == year,
                cancellationToken);
            if (sequence == null)
            {
                _db.AssetNumberSequences.Add(new AssetNumberSequence
                {
                    CompanyId = entity.CompanyId,
                    AssetCategoryId = entity.AssetCategoryId,
                    Year = year,
                    LastSequence = sequenceValue,
                    CreatedAt = DateTime.UtcNow
                });
            }
            else if (sequenceValue > sequence.LastSequence)
            {
                sequence.LastSequence = sequenceValue;
                sequence.UpdatedAt = DateTime.UtcNow;
            }
        }

        public async Task UpdateAsync(
            AssetEditDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue)
            {
                throw new InvalidOperationException("缺少資產識別碼。");
            }

            var entity = await _db.Assets.FirstOrDefaultAsync(
                x => x.Id == model.Id.Value && x.AssetDomainCode == AssetDomainCodes.General,
                cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的總務資產資料。");

            await ValidateUpdateAsync(model, entity, cancellationToken);

            entity.AssetNo = NormalizeOptional(model.AssetNo);
            entity.AssetName = NormalizeRequired(model.AssetName);
            entity.ComputerName = null;
            entity.AssetCategoryId = model.AssetCategoryId!.Value;
            entity.ProjectId = model.ProjectId;
            entity.VendorId = model.VendorId;
            entity.Brand = NormalizeOptional(model.Brand);
            entity.Model = NormalizeOptional(model.Model);
            entity.SerialNo = NormalizeOptional(model.SerialNo);
            entity.InvoiceNo = NormalizeOptional(model.InvoiceNo);
            entity.PurchaseRequestNo = NormalizeOptional(model.PurchaseRequestNo);
            entity.PurchaseDate = model.PurchaseDate?.Date;
            entity.WarrantyEndDate = model.WarrantyEndDate?.Date;
            entity.Purpose = NormalizeOptional(model.Purpose);
            entity.Remarks = NormalizeOptional(model.Remarks);
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeactivateAsync(
            int id,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var entity = await _db.Assets.FirstOrDefaultAsync(
                x => x.Id == id && x.AssetDomainCode == AssetDomainCodes.General,
                cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的總務資產資料。");

            entity.IsActive = false;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task ValidateUpdateAsync(AssetEditDto model, Asset entity, CancellationToken cancellationToken)
        {
            var assetNo = NormalizeOptional(model.AssetNo);
            if (assetNo != null)
            {
                var exists = await _db.Assets.AsNoTracking()
                    .AnyAsync(x => x.AssetNo == assetNo && x.Id != entity.Id, cancellationToken);
                if (exists)
                {
                    throw new InvalidOperationException($"財產編號「{assetNo}」已存在。");
                }
            }

            if (model.CompanyId != entity.CompanyId)
            {
                throw new InvalidOperationException("所屬公司不可在一般編輯直接修改；如需調整，請使用資產異動留下完整紀錄。");
            }

            if (!string.IsNullOrWhiteSpace(entity.AssetNo) && model.AssetCategoryId != entity.AssetCategoryId)
            {
                throw new InvalidOperationException("財產編號已建立，資產類別不可直接修改；如為誤建資料，請封存後重新建立。");
            }

            if (model.ProjectId.HasValue && !await _db.Projects.AnyAsync(x => x.Id == model.ProjectId.Value, cancellationToken))
            {
                throw new InvalidOperationException("專案編號不存在，請重新選擇。");
            }

            if (model.VendorId.HasValue &&
                !await _db.Vendors.AnyAsync(x => x.Id == model.VendorId.Value && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("購買廠商不存在或已停用，請重新選擇。");
            }

            await EnsureGeneralAssetCategoryAsync(model.AssetCategoryGroupId, model.AssetCategoryId, cancellationToken);
        }

        private async Task ValidateAsync(AssetEditDto model, CancellationToken cancellationToken)
        {
            var assetNo = NormalizeOptional(model.AssetNo);
            if (assetNo != null &&
                await _db.Assets.AsNoTracking().AnyAsync(x => x.AssetNo == assetNo, cancellationToken))
            {
                throw new InvalidOperationException($"財產編號「{assetNo}」已存在。");
            }

            if (!model.CompanyId.HasValue ||
                !await _db.Companies.AnyAsync(x => x.Id == model.CompanyId.Value && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("所屬公司不存在或已停用，請重新選擇。");
            }

            if (model.ProjectId.HasValue && !await _db.Projects.AnyAsync(x => x.Id == model.ProjectId.Value, cancellationToken))
            {
                throw new InvalidOperationException("專案編號不存在，請重新選擇。");
            }

            if (model.DepartmentId.HasValue)
            {
                var departmentValid = await _db.Departments.AnyAsync(
                    x => x.Id == model.DepartmentId.Value &&
                         x.CompanyId == model.CompanyId.Value &&
                         x.IsActive,
                    cancellationToken);
                if (!departmentValid)
                {
                    throw new InvalidOperationException("保管部門不存在、已停用，或不屬於所選公司。");
                }
            }

            if (model.AssignedEmployeeId.HasValue &&
                !await _db.Employees.AnyAsync(x => x.Id == model.AssignedEmployeeId.Value && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("使用人不存在或已停用，請重新選擇。");
            }

            if (model.VendorId.HasValue &&
                !await _db.Vendors.AnyAsync(x => x.Id == model.VendorId.Value && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("購買廠商不存在或已停用，請重新選擇。");
            }

            await EnsureGeneralAssetCategoryAsync(model.AssetCategoryGroupId, model.AssetCategoryId, cancellationToken);
            await EnsureCodeAsync(model.AssetStatusId, AssetCodeTypes.Status, "資產狀態", true, cancellationToken);
            await EnsureCodeAsync(model.AssetLocationId, AssetCodeTypes.Location, "所在地點", false, cancellationToken);

            var statusCode = await GetRequiredCodeAsync(model.AssetStatusId!.Value, AssetCodeTypes.Status, cancellationToken);
            if (statusCode is not AssetStatusCodes.InUse and not AssetStatusCodes.Spare)
            {
                throw new InvalidOperationException("新增資產的初始狀態僅可選擇「使用中」或「備用」；維修中、待汰換與已報廢必須透過資產異動產生。");
            }

            // 總務資產可依地點共同使用，不要求「使用中」一定綁定個人。
            if (statusCode == AssetStatusCodes.Spare && model.AssignedEmployeeId.HasValue)
            {
                throw new InvalidOperationException("初始狀態為「備用」時不可指定使用人；如已交付使用，請將初始狀態改為「使用中」。");
            }
        }

        private async Task<string> GetAssetCategoryCodeAsync(int assetCategoryId, CancellationToken cancellationToken)
        {
            var categoryCode = await (
                from category in _db.CommonCodes.AsNoTracking()
                join categoryGroup in _db.CommonCodes.AsNoTracking()
                    on category.CodeGroup equals categoryGroup.Code
                where category.Id == assetCategoryId
                      && category.CodeType == AssetCodeTypes.Category
                      && category.IsActive
                      && categoryGroup.CodeType == AssetCodeTypes.CategoryGroup
                      && categoryGroup.CodeGroup == AssetDomainCodes.General
                      && categoryGroup.IsActive
                select category.Code)
                .SingleOrDefaultAsync(cancellationToken);

            return categoryCode
                ?? throw new InvalidOperationException("資產類別不存在、已停用，或不屬於總務資產，請重新選擇。");
        }

        private async Task EnsureGeneralAssetCategoryAsync(
            int? groupId,
            int? categoryId,
            CancellationToken cancellationToken)
        {
            if (!groupId.HasValue)
            {
                throw new InvalidOperationException("請選擇資產群組。");
            }

            if (!categoryId.HasValue)
            {
                throw new InvalidOperationException("請選擇資產類別。");
            }

            var valid = await (
                from category in _db.CommonCodes.AsNoTracking()
                join categoryGroup in _db.CommonCodes.AsNoTracking()
                    on category.CodeGroup equals categoryGroup.Code
                where categoryGroup.Id == groupId.Value
                      && categoryGroup.CodeType == AssetCodeTypes.CategoryGroup
                      && categoryGroup.CodeGroup == AssetDomainCodes.General
                      && categoryGroup.IsActive
                      && category.Id == categoryId.Value
                      && category.CodeType == AssetCodeTypes.Category
                      && category.IsActive
                select category.Id)
                .AnyAsync(cancellationToken);

            if (!valid)
            {
                throw new InvalidOperationException("資產類別不存在、已停用，或不屬於所選的總務資產群組。");
            }
        }

        private async Task<int?> GetGeneralCategoryGroupIdByCategoryIdAsync(
            int? categoryId,
            CancellationToken cancellationToken)
        {
            if (!categoryId.HasValue)
            {
                return null;
            }

            return await (
                from category in _db.CommonCodes.AsNoTracking()
                join categoryGroup in _db.CommonCodes.AsNoTracking()
                    on category.CodeGroup equals categoryGroup.Code
                where category.Id == categoryId.Value
                      && category.CodeType == AssetCodeTypes.Category
                      && categoryGroup.CodeType == AssetCodeTypes.CategoryGroup
                      && categoryGroup.CodeGroup == AssetDomainCodes.General
                select (int?)categoryGroup.Id)
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<AssetLookupOptionDto?> GetGeneralCategoryGroupByCodeAsync(
            string? groupCode,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(groupCode))
            {
                return null;
            }

            return await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == AssetCodeTypes.CategoryGroup
                            && x.CodeGroup == AssetDomainCodes.General
                            && x.Code == groupCode
                            && x.IsActive)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.Code,
                    Name = x.Name
                })
                .SingleOrDefaultAsync(cancellationToken);
        }

        private async Task<Dictionary<string, string>> GetGeneralCategoryGroupNamesAsync(
            IEnumerable<string> groupCodes,
            CancellationToken cancellationToken)
        {
            var codes = groupCodes
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (codes.Count == 0)
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            var rows = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == AssetCodeTypes.CategoryGroup
                            && x.CodeGroup == AssetDomainCodes.General
                            && x.IsActive
                            && codes.Contains(x.Code))
                .Select(x => new { x.Code, x.Name })
                .ToListAsync(cancellationToken);

            return rows.ToDictionary(x => x.Code, x => x.Name, StringComparer.OrdinalIgnoreCase);
        }

        private async Task<string> GetRequiredCodeAsync(int id, string codeType, CancellationToken cancellationToken)
        {
            return await _db.CommonCodes.AsNoTracking()
                .Where(x => x.Id == id && x.CodeType == codeType && x.IsActive)
                .Select(x => x.Code)
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException($"必要的系統代碼「{codeType}/{id}」不存在或已停用。");
        }

        private async Task<int> GetRequiredCodeIdAsync(string codeType, string code, CancellationToken cancellationToken)
        {
            var id = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == codeType && x.Code == code && x.IsActive)
                .Select(x => (int?)x.Id)
                .SingleOrDefaultAsync(cancellationToken);

            return id ?? throw new InvalidOperationException($"必要的系統代碼「{codeType}/{code}」不存在或已停用。");
        }

        private async Task EnsureCodeAsync(
            int? id,
            string codeType,
            string fieldName,
            bool required,
            CancellationToken cancellationToken)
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

        private static int ExtractSequence(string assetNo, string numberPrefix)
        {
            if (!assetNo.StartsWith(numberPrefix, StringComparison.OrdinalIgnoreCase) ||
                assetNo.Length != numberPrefix.Length + 5 ||
                assetNo[numberPrefix.Length] < 'A' ||
                assetNo[numberPrefix.Length] > 'L' ||
                assetNo[numberPrefix.Length + 1] != '-')
            {
                return 0;
            }

            return int.TryParse(assetNo.AsSpan(assetNo.Length - 3), out var sequence)
                ? sequence
                : 0;
        }

        private static string NormalizeRequired(string? value)
        {
            var normalized = value?.Trim();
            return string.IsNullOrWhiteSpace(normalized)
                ? throw new InvalidOperationException("必要欄位不可為空白。")
                : normalized;
        }

        private static string? NormalizeOptional(string? value)
        {
            var normalized = value?.Trim();
            return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
        }
    }
}
