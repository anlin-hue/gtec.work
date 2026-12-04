using GTec.Application.Common.Models;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.GeneralAssets
{
    public class SoftwareAssetService : ISoftwareAssetService
    {
        private readonly ApplicationDbContext _db;
        public SoftwareAssetService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<SoftwareAssetListItemDto>> GetPagedListAsync(
            SoftwareAssetListFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : Math.Min(filter.PageSize, 100);

            var query = _db.SoftwareLicenses.AsNoTracking()
                .Where(x => x.Asset != null
                            && x.Asset.AssetDomainCode == AssetDomainCodes.It
                            && x.Asset.AssetCategory != null
                            && x.Asset.AssetCategory.Code == "SOFTWARE")
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.Asset!.AssetName.Contains(keyword)
                    || (x.Asset.Brand != null && x.Asset.Brand.Contains(keyword))
                    || (x.Asset.Model != null && x.Asset.Model.Contains(keyword))
                    || (x.Asset.InvoiceNo != null && x.Asset.InvoiceNo.Contains(keyword))
                    || (x.Asset.PurchaseRequestNo != null && x.Asset.PurchaseRequestNo.Contains(keyword))
                    || (x.AdministratorEmail != null && x.AdministratorEmail.Contains(keyword))
                    || (x.LicenseReferenceNo != null && x.LicenseReferenceNo.Contains(keyword))
                    || (x.LicenseKeyLast5 != null && x.LicenseKeyLast5.Contains(keyword))
                    || x.Assignments.Any(a => a.IsActive
                        && ((a.DeviceAsset != null && ((a.DeviceAsset.ComputerName != null && a.DeviceAsset.ComputerName.Contains(keyword)) || a.DeviceAsset.AssetName.Contains(keyword)))
                            || (a.AssignedEmployee != null && a.AssignedEmployee.DisplayName.Contains(keyword))
                            || (a.Project != null && (a.Project.ProjectNo.Contains(keyword) || a.Project.ProjectNameCN.Contains(keyword))))));
            }

            if (filter.CompanyId.HasValue)
            {
                query = query.Where(x => x.Asset!.CompanyId == filter.CompanyId.Value);
            }

            if (filter.ProjectId.HasValue)
            {
                query = query.Where(x => x.Asset!.ProjectId == filter.ProjectId.Value
                                         || x.Assignments.Any(a => a.IsActive && a.ProjectId == filter.ProjectId.Value));
            }

            if (!string.IsNullOrWhiteSpace(filter.LicenseTypeCode))
            {
                var code = filter.LicenseTypeCode.Trim();
                query = query.Where(x => x.LicenseTypeCode == code);
            }

            if (!string.IsNullOrWhiteSpace(filter.LicenseStatusCode))
            {
                var code = filter.LicenseStatusCode.Trim();
                query = query.Where(x => x.LicenseStatusCode == code);
            }

            if (!string.IsNullOrWhiteSpace(filter.AdministratorEmail))
            {
                var email = filter.AdministratorEmail.Trim();
                query = query.Where(x => x.AdministratorEmail != null && x.AdministratorEmail.Contains(email));
            }

            query = filter.IsActive.HasValue
                ? query.Where(x => x.Asset!.IsActive == filter.IsActive.Value)
                : query.Where(x => x.Asset!.IsActive);

            var totalCount = await query.CountAsync(cancellationToken);
            var sortField = (filter.SortField ?? "AssetName").Trim();
            var descending = string.Equals(filter.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);

            query = sortField switch
            {
                "Brand" => descending
                    ? query.OrderByDescending(x => x.Asset!.Brand).ThenByDescending(x => x.Asset!.AssetName)
                    : query.OrderBy(x => x.Asset!.Brand).ThenBy(x => x.Asset!.AssetName),
                "LicenseType" => descending
                    ? query.OrderByDescending(x => x.LicenseTypeCode).ThenByDescending(x => x.Asset!.AssetName)
                    : query.OrderBy(x => x.LicenseTypeCode).ThenBy(x => x.Asset!.AssetName),
                "LicenseStatus" => descending
                    ? query.OrderByDescending(x => x.LicenseStatusCode).ThenByDescending(x => x.Asset!.AssetName)
                    : query.OrderBy(x => x.LicenseStatusCode).ThenBy(x => x.Asset!.AssetName),
                "AdministratorEmail" => descending
                    ? query.OrderByDescending(x => x.AdministratorEmail).ThenByDescending(x => x.Asset!.AssetName)
                    : query.OrderBy(x => x.AdministratorEmail).ThenBy(x => x.Asset!.AssetName),
                "LicenseEndDate" => descending
                    ? query.OrderByDescending(x => x.LicenseEndDate).ThenByDescending(x => x.Asset!.AssetName)
                    : query.OrderBy(x => x.LicenseEndDate == null).ThenBy(x => x.LicenseEndDate).ThenBy(x => x.Asset!.AssetName),
                _ => descending
                    ? query.OrderByDescending(x => x.Asset!.AssetName).ThenByDescending(x => x.AssetId)
                    : query.OrderBy(x => x.Asset!.AssetName).ThenBy(x => x.AssetId)
            };

            var rawItems = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new
                {
                    x.AssetId,
                    x.Asset!.AssetName,
                    x.Asset.Brand,
                    x.Asset.Model,
                    CompanyName = x.Asset.Company!.CompanyName,
                    ProjectNo = x.Asset.Project != null ? x.Asset.Project.ProjectNo : null,
                    x.LicenseTypeCode,
                    x.LicenseStatusCode,
                    x.LicenseKeyLast5,
                    x.AdministratorEmail,
                    x.SeatCount,
                    x.LicenseEndDate,
                    ActiveAssignmentCount = x.Assignments.Count(a => a.IsActive),
                    CurrentDeviceName = x.Assignments
                        .Where(a => a.IsActive && a.DeviceAsset != null)
                        .OrderByDescending(a => a.AssignedAt)
                        .Select(a => a.DeviceAsset!.ComputerName ?? a.DeviceAsset.AssetNo ?? a.DeviceAsset.AssetName)
                        .FirstOrDefault(),
                    CurrentEmployeeName = x.Assignments
                        .Where(a => a.IsActive && a.AssignedEmployee != null)
                        .OrderByDescending(a => a.AssignedAt)
                        .Select(a => a.AssignedEmployee!.DisplayName)
                        .FirstOrDefault(),
                    CurrentLocationName = x.Assignments
                        .Where(a => a.IsActive && a.AssetLocation != null)
                        .OrderByDescending(a => a.AssignedAt)
                        .Select(a => a.AssetLocation!.Name)
                        .FirstOrDefault(),
                    x.Asset.IsActive
                })
                .ToListAsync(cancellationToken);

            var items = rawItems.Select(x => new SoftwareAssetListItemDto
            {
                AssetId = x.AssetId,
                AssetName = x.AssetName,
                Brand = x.Brand,
                Model = x.Model,
                CompanyName = x.CompanyName,
                ProjectNo = x.ProjectNo,
                LicenseTypeCode = x.LicenseTypeCode,
                LicenseTypeName = GetLicenseTypeName(x.LicenseTypeCode),
                LicenseStatusCode = x.LicenseStatusCode,
                LicenseStatusName = GetLicenseStatusName(x.LicenseStatusCode),
                LicenseKeyLast5 = x.LicenseKeyLast5,
                AdministratorEmail = x.AdministratorEmail,
                SeatCount = x.SeatCount,
                LicenseEndDate = x.LicenseEndDate,
                ActiveAssignmentCount = x.ActiveAssignmentCount,
                CurrentDeviceName = x.CurrentDeviceName,
                CurrentEmployeeName = x.CurrentEmployeeName,
                CurrentLocationName = x.CurrentLocationName,
                IsActive = x.IsActive
            }).ToList();

            return new PagedResult<SoftwareAssetListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<SoftwareAssetDetailsDto?> GetByIdAsync(
            int assetId,
            CancellationToken cancellationToken = default)
        {
            var raw = await _db.SoftwareLicenses.AsNoTracking()
                .Where(x => x.AssetId == assetId
                            && x.Asset != null
                            && x.Asset.AssetCategory != null
                            && x.Asset.AssetCategory.Code == "SOFTWARE")
                .Select(x => new
                {
                    x.AssetId,
                    x.Asset!.AssetName,
                    x.Asset.AssetNo,
                    x.Asset.Brand,
                    x.Asset.Model,
                    x.Asset.CompanyId,
                    CompanyName = x.Asset.Company!.CompanyName,
                    x.Asset.ProjectId,
                    ProjectNo = x.Asset.Project != null ? x.Asset.Project.ProjectNo : null,
                    ProjectName = x.Asset.Project != null ? x.Asset.Project.ProjectNameCN : null,
                    x.Asset.VendorId,
                    VendorName = x.Asset.Vendor != null ? x.Asset.Vendor.VendorName : null,
                    x.Asset.InvoiceNo,
                    x.Asset.PurchaseRequestNo,
                    x.Asset.PurchaseDate,
                    x.LicenseTypeCode,
                    x.LicenseKey,
                    x.LicenseKeyLast5,
                    HasLicenseKey = x.LicenseKey != null,
                    x.AdministratorEmail,
                    x.LicenseReferenceNo,
                    x.SeatCount,
                    x.LicenseStartDate,
                    x.LicenseEndDate,
                    x.AutoRenew,
                    x.LicenseStatusCode,
                    AssetRemarks = x.Asset.Remarks,
                    LicenseRemarks = x.Remarks,
                    x.Asset.IsActive,
                    x.Asset.CreatedAt,
                    x.Asset.UpdatedAt,
                    Assignments = x.Assignments
                        .OrderByDescending(a => a.IsActive)
                        .ThenByDescending(a => a.AssignedAt)
                        .Select(a => new SoftwareAssignmentDto
                        {
                            Id = a.Id,
                            SoftwareLicenseId = a.SoftwareLicenseId,
                            DeviceAssetId = a.DeviceAssetId,
                            DeviceAssetNo = a.DeviceAsset != null ? a.DeviceAsset.AssetNo : null,
                            DeviceComputerName = a.DeviceAsset != null ? a.DeviceAsset.ComputerName : null,
                            DeviceAssetName = a.DeviceAsset != null ? a.DeviceAsset.AssetName : null,
                            AssignedEmployeeId = a.AssignedEmployeeId,
                            AssignedEmployeeName = a.AssignedEmployee != null ? a.AssignedEmployee.DisplayName : null,
                            AssetLocationId = a.AssetLocationId,
                            AssetLocationName = a.AssetLocation != null ? a.AssetLocation.Name : null,
                            ProjectId = a.ProjectId,
                            ProjectNo = a.Project != null ? a.Project.ProjectNo : null,
                            ProjectName = a.Project != null ? a.Project.ProjectNameCN : null,
                            AssignedAt = a.AssignedAt,
                            UnassignedAt = a.UnassignedAt,
                            IsActive = a.IsActive,
                            Remarks = a.Remarks
                        })
                        .ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (raw == null)
            {
                return null;
            }

            var fullLicenseKey = raw.LicenseKey;

            return new SoftwareAssetDetailsDto
            {
                AssetId = raw.AssetId,
                AssetName = raw.AssetName,
                AssetNo = raw.AssetNo,
                Brand = raw.Brand,
                Model = raw.Model,
                CompanyId = raw.CompanyId,
                CompanyName = raw.CompanyName,
                ProjectId = raw.ProjectId,
                ProjectNo = raw.ProjectNo,
                ProjectName = raw.ProjectName,
                VendorId = raw.VendorId,
                VendorName = raw.VendorName,
                InvoiceNo = raw.InvoiceNo,
                PurchaseRequestNo = raw.PurchaseRequestNo,
                PurchaseDate = raw.PurchaseDate,
                LicenseTypeCode = raw.LicenseTypeCode,
                LicenseTypeName = GetLicenseTypeName(raw.LicenseTypeCode),
                LicenseKey = fullLicenseKey,
                LicenseKeyLast5 = raw.LicenseKeyLast5,
                HasLicenseKey = !string.IsNullOrWhiteSpace(fullLicenseKey),
                AdministratorEmail = raw.AdministratorEmail,
                LicenseReferenceNo = raw.LicenseReferenceNo,
                SeatCount = raw.SeatCount,
                LicenseStartDate = raw.LicenseStartDate,
                LicenseEndDate = raw.LicenseEndDate,
                AutoRenew = raw.AutoRenew,
                LicenseStatusCode = raw.LicenseStatusCode,
                LicenseStatusName = GetLicenseStatusName(raw.LicenseStatusCode),
                AssetRemarks = raw.AssetRemarks,
                LicenseRemarks = raw.LicenseRemarks,
                IsActive = raw.IsActive,
                CreatedAt = raw.CreatedAt,
                UpdatedAt = raw.UpdatedAt,
                Assignments = raw.Assignments
            };
        }

        public async Task<SoftwareAssetEditDto> GetForEditAsync(
            int assetId,
            CancellationToken cancellationToken = default)
        {
            var model = await _db.SoftwareLicenses.AsNoTracking()
                .Where(x => x.AssetId == assetId
                            && x.Asset != null
                            && x.Asset.AssetCategory != null
                            && x.Asset.AssetCategory.Code == "SOFTWARE")
                .Select(x => new SoftwareAssetEditDto
                {
                    AssetId = x.AssetId,
                    AssetName = x.Asset!.AssetName,
                    Brand = x.Asset.Brand,
                    Model = x.Asset.Model,
                    CompanyId = x.Asset.CompanyId,
                    ProjectId = x.Asset.ProjectId,
                    VendorId = x.Asset.VendorId,
                    InvoiceNo = x.Asset.InvoiceNo,
                    PurchaseRequestNo = x.Asset.PurchaseRequestNo,
                    PurchaseDate = x.Asset.PurchaseDate,
                    LicenseTypeCode = x.LicenseTypeCode,
                    AdministratorEmail = x.AdministratorEmail,
                    LicenseReferenceNo = x.LicenseReferenceNo,
                    SeatCount = x.SeatCount,
                    LicenseStartDate = x.LicenseStartDate,
                    LicenseEndDate = x.LicenseEndDate,
                    AutoRenew = x.AutoRenew,
                    LicenseStatusCode = x.LicenseStatusCode,
                    AssetRemarks = x.Asset.Remarks,
                    LicenseRemarks = x.Remarks,
                    IsActive = x.Asset.IsActive,
                    LicenseKey = x.LicenseKey,
                    HasStoredLicenseKey = x.LicenseKey != null,
                    StoredLicenseKeyLast5 = x.LicenseKeyLast5,
                    DeviceAssetId = x.Assignments.Where(a => a.IsActive).OrderByDescending(a => a.AssignedAt).Select(a => a.DeviceAssetId).FirstOrDefault(),
                    AssignedEmployeeId = x.Assignments.Where(a => a.IsActive).OrderByDescending(a => a.AssignedAt).Select(a => a.AssignedEmployeeId).FirstOrDefault(),
                    AssetLocationId = x.Assignments.Where(a => a.IsActive).OrderByDescending(a => a.AssignedAt).Select(a => a.AssetLocationId).FirstOrDefault(),
                    AssignedAt = x.Assignments.Where(a => a.IsActive).OrderByDescending(a => a.AssignedAt).Select(a => (DateTime?)a.AssignedAt).FirstOrDefault() ?? DateTime.Today,
                    AssignmentRemarks = x.Assignments.Where(a => a.IsActive).OrderByDescending(a => a.AssignedAt).Select(a => a.Remarks).FirstOrDefault()
                })
                .FirstOrDefaultAsync(cancellationToken);

            return model ?? throw new KeyNotFoundException("找不到指定的軟體資產。");
        }

        public async Task<SoftwareAssetEditOptionsDto> GetEditOptionsAsync(
            CancellationToken cancellationToken = default)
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
                .OrderByDescending(x => x.IsActive).ThenByDescending(x => x.ProjectNo)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.ProjectNo,
                    Name = x.ProjectNameCN,
                    SecondaryText = x.IsActive ? "啟用中" : "已停用"
                })
                .ToListAsync(cancellationToken);

            var vendors = await _db.Vendors.AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder).ThenBy(x => x.VendorName)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.VendorCode,
                    Name = x.VendorName,
                    SecondaryText = x.TaxIdNumber
                })
                .ToListAsync(cancellationToken);

            var devices = await _db.Assets.AsNoTracking()
                .Where(x => x.IsActive
                            && x.AssetDomainCode == AssetDomainCodes.It
                            && x.AssetCategory != null
                            && x.AssetCategory.Code != "SOFTWARE")
                .OrderBy(x => x.ComputerName == null).ThenBy(x => x.ComputerName).ThenBy(x => x.AssetNo)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    Code = x.ComputerName ?? x.AssetNo ?? x.Id.ToString(),
                    Name = x.AssetName,
                    SecondaryText = x.AssignedEmployee != null ? x.AssignedEmployee.DisplayName : null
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

            var codes = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.IsActive
                            && (x.CodeType == AssetCodeTypes.Location
                                || x.CodeType == "SOFTWARE_LICENSE_TYPE"
                                || x.CodeType == "SOFTWARE_LICENSE_STATUS"))
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Code)
                .Select(x => new AssetLookupOptionDto
                {
                    Id = x.Id,
                    ParentId = null,
                    Code = x.Code,
                    Name = x.Name,
                    SecondaryText = x.CodeType
                })
                .ToListAsync(cancellationToken);

            return new SoftwareAssetEditOptionsDto
            {
                Companies = companies,
                Projects = projects,
                Vendors = vendors,
                Devices = devices,
                Employees = employees,
                Locations = codes.Where(x => x.SecondaryText == AssetCodeTypes.Location).ToList(),
                LicenseTypes = codes.Where(x => x.SecondaryText == "SOFTWARE_LICENSE_TYPE").ToList(),
                LicenseStatuses = codes.Where(x => x.SecondaryText == "SOFTWARE_LICENSE_STATUS").ToList()
            };
        }

        public async Task<int> CreateAsync(
            SoftwareAssetEditDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            ValidateModel(model);
            if (model.LicenseStatusCode == SoftwareLicenseStatusCodes.Assigned)
            {
                throw new InvalidOperationException("新增軟體資產時尚無使用分配，授權狀態不可設定為「使用中」。");
            }

            var now = DateTime.UtcNow;
            var categoryId = await GetRequiredCodeIdAsync(AssetCodeTypes.Category, "SOFTWARE", cancellationToken);
            var assetStatusCode = GetAssetStatusCode(model.LicenseStatusCode);
            var assetStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, assetStatusCode, cancellationToken);

            await ValidateMasterReferencesAsync(model, cancellationToken);

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

            var asset = new Asset
            {
                AssetDomainCode = AssetDomainCodes.It,
                AssetName = NormalizeRequired(model.AssetName),
                AssetCategoryId = categoryId,
                AssetStatusId = assetStatusId,
                CompanyId = model.CompanyId!.Value,
                ProjectId = model.ProjectId,
                VendorId = model.VendorId,
                Brand = Normalize(model.Brand),
                Model = Normalize(model.Model),
                InvoiceNo = Normalize(model.InvoiceNo),
                PurchaseRequestNo = Normalize(model.PurchaseRequestNo),
                PurchaseDate = model.PurchaseDate?.Date,
                Remarks = Normalize(model.AssetRemarks),
                IsActive = model.IsActive,
                CreatedBy = userId,
                CreatedAt = now
            };

            _db.Assets.Add(asset);
            await _db.SaveChangesAsync(cancellationToken);

            var licenseKey = Normalize(model.LicenseKey);
            var license = new SoftwareLicense
            {
                AssetId = asset.Id,
                LicenseTypeCode = model.LicenseTypeCode,
                LicenseKey = licenseKey,
                LicenseKeyLast5 = GetLastCharacters(licenseKey, 5),
                AdministratorEmail = Normalize(model.AdministratorEmail),
                LicenseReferenceNo = Normalize(model.LicenseReferenceNo),
                SeatCount = model.SeatCount,
                LicenseStartDate = model.LicenseStartDate?.Date,
                LicenseEndDate = model.LicenseEndDate?.Date,
                AutoRenew = model.AutoRenew,
                LicenseStatusCode = model.LicenseStatusCode,
                Remarks = Normalize(model.LicenseRemarks),
                CreatedBy = userId,
                CreatedAt = now
            };

            _db.SoftwareLicenses.Add(license);
            await _db.SaveChangesAsync(cancellationToken);

            if (model.DeviceAssetId.HasValue || model.AssignedEmployeeId.HasValue || model.AssetLocationId.HasValue)
            {
                var assignmentModel = new SoftwareAssignmentEditDto
                {
                    SoftwareLicenseId = asset.Id,
                    DeviceAssetId = model.DeviceAssetId,
                    AssignedEmployeeId = model.AssignedEmployeeId,
                    AssetLocationId = model.AssetLocationId,
                    ProjectId = model.ProjectId,
                    AssignedAt = model.AssignedAt.Date,
                    Remarks = model.AssignmentRemarks
                };
                await ValidateAssignmentReferencesAsync(assignmentModel, cancellationToken);
                _db.SoftwareAssignments.Add(new SoftwareAssignment
                {
                    SoftwareLicenseId = asset.Id,
                    DeviceAssetId = model.DeviceAssetId,
                    AssignedEmployeeId = model.AssignedEmployeeId,
                    AssetLocationId = model.AssetLocationId,
                    ProjectId = model.ProjectId,
                    AssignedAt = model.AssignedAt.Date,
                    IsActive = true,
                    Remarks = Normalize(model.AssignmentRemarks),
                    CreatedBy = userId,
                    CreatedAt = now
                });
                license.LicenseStatusCode = SoftwareLicenseStatusCodes.Assigned;
                asset.AssignedEmployeeId = model.AssignedEmployeeId;
                asset.AssetLocationId = model.AssetLocationId;
                asset.AssetStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, AssetStatusCodes.InUse, cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return asset.Id;
        }

        public async Task UpdateAsync(
            SoftwareAssetEditDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            if (!model.AssetId.HasValue)
            {
                throw new InvalidOperationException("缺少軟體資產識別碼。");
            }

            ValidateModel(model);
            await ValidateMasterReferencesAsync(model, cancellationToken);

            var license = await _db.SoftwareLicenses
                .Include(x => x.Asset)
                .ThenInclude(x => x!.AssetCategory)
                .Include(x => x.Assignments.Where(a => a.IsActive))
                .FirstOrDefaultAsync(x => x.AssetId == model.AssetId.Value, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的軟體資產。");

            if (license.Asset?.AssetCategory?.Code != "SOFTWARE")
            {
                throw new InvalidOperationException("指定資產不是軟體資產。");
            }

            var hasRequestedAssignment = model.DeviceAssetId.HasValue || model.AssignedEmployeeId.HasValue || model.AssetLocationId.HasValue;
            var activeAssignmentCount = hasRequestedAssignment ? 1 : 0;
            if (model.SeatCount < activeAssignmentCount)
            {
                throw new InvalidOperationException("授權席次不可小於目前使用中的 1 席。");
            }

            var now = DateTime.UtcNow;
            var effectiveLicenseStatusCode = hasRequestedAssignment
                ? SoftwareLicenseStatusCodes.Assigned
                : (model.LicenseStatusCode == SoftwareLicenseStatusCodes.Assigned ? SoftwareLicenseStatusCodes.Available : model.LicenseStatusCode);
            var assetStatusCode = GetAssetStatusCode(effectiveLicenseStatusCode);

            license.Asset.AssetName = NormalizeRequired(model.AssetName);
            license.Asset.Brand = Normalize(model.Brand);
            license.Asset.Model = Normalize(model.Model);
            license.Asset.CompanyId = model.CompanyId!.Value;
            license.Asset.ProjectId = model.ProjectId;
            license.Asset.VendorId = model.VendorId;
            license.Asset.InvoiceNo = Normalize(model.InvoiceNo);
            license.Asset.PurchaseRequestNo = Normalize(model.PurchaseRequestNo);
            license.Asset.PurchaseDate = model.PurchaseDate?.Date;
            license.Asset.Remarks = Normalize(model.AssetRemarks);
            license.Asset.IsActive = model.IsActive;
            license.Asset.AssetStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, assetStatusCode, cancellationToken);
            license.Asset.UpdatedBy = userId;
            license.Asset.UpdatedAt = now;

            license.LicenseTypeCode = model.LicenseTypeCode;
            license.AdministratorEmail = Normalize(model.AdministratorEmail);
            license.LicenseReferenceNo = Normalize(model.LicenseReferenceNo);
            license.SeatCount = model.SeatCount;
            license.LicenseStartDate = model.LicenseStartDate?.Date;
            license.LicenseEndDate = model.LicenseEndDate?.Date;
            license.AutoRenew = model.AutoRenew;
            license.LicenseStatusCode = effectiveLicenseStatusCode;
            license.Remarks = Normalize(model.LicenseRemarks);
            license.UpdatedBy = userId;
            license.UpdatedAt = now;

            var replacementKey = Normalize(model.LicenseKey);
            if (replacementKey != null)
            {
                license.LicenseKey = replacementKey;
                license.LicenseKeyLast5 = GetLastCharacters(replacementKey, 5);
            }

            var currentAssignment = license.Assignments.OrderByDescending(x => x.AssignedAt).FirstOrDefault();
            if (hasRequestedAssignment)
            {
                var assignmentModel = new SoftwareAssignmentEditDto
                {
                    SoftwareLicenseId = model.AssetId.Value,
                    DeviceAssetId = model.DeviceAssetId,
                    AssignedEmployeeId = model.AssignedEmployeeId,
                    AssetLocationId = model.AssetLocationId,
                    ProjectId = model.ProjectId,
                    AssignedAt = model.AssignedAt.Date,
                    Remarks = model.AssignmentRemarks
                };
                await ValidateAssignmentReferencesAsync(assignmentModel, cancellationToken);

                if (currentAssignment == null)
                {
                    currentAssignment = new SoftwareAssignment
                    {
                        SoftwareLicenseId = model.AssetId.Value,
                        IsActive = true,
                        CreatedBy = userId,
                        CreatedAt = now
                    };
                    _db.SoftwareAssignments.Add(currentAssignment);
                }
                currentAssignment.DeviceAssetId = model.DeviceAssetId;
                currentAssignment.AssignedEmployeeId = model.AssignedEmployeeId;
                currentAssignment.AssetLocationId = model.AssetLocationId;
                currentAssignment.ProjectId = model.ProjectId;
                currentAssignment.AssignedAt = model.AssignedAt.Date;
                currentAssignment.UnassignedAt = null;
                currentAssignment.IsActive = true;
                currentAssignment.Remarks = Normalize(model.AssignmentRemarks);
                currentAssignment.UpdatedBy = userId;
                currentAssignment.UpdatedAt = now;
                license.Asset.AssignedEmployeeId = model.AssignedEmployeeId;
                license.Asset.AssetLocationId = model.AssetLocationId;
                license.Asset.AssetStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, AssetStatusCodes.InUse, cancellationToken);
            }
            else if (currentAssignment != null)
            {
                currentAssignment.IsActive = false;
                currentAssignment.UnassignedAt = now;
                currentAssignment.UpdatedBy = userId;
                currentAssignment.UpdatedAt = now;
                license.Asset.AssignedEmployeeId = null;
                license.Asset.AssetLocationId = null;
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeactivateAsync(
            int assetId,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var license = await _db.SoftwareLicenses
                .Include(x => x.Asset)
                .Include(x => x.Assignments.Where(a => a.IsActive))
                .FirstOrDefaultAsync(x => x.AssetId == assetId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的軟體資產。");

            var now = DateTime.UtcNow;
            if (license.Asset != null)
            {
                license.Asset.IsActive = false;
                license.Asset.AssetStatusId = await GetRequiredCodeIdAsync(
                    AssetCodeTypes.Status,
                    AssetStatusCodes.Retired,
                    cancellationToken);
                license.Asset.UpdatedBy = userId;
                license.Asset.UpdatedAt = now;
            }

            license.LicenseStatusCode = SoftwareLicenseStatusCodes.Cancelled;
            license.UpdatedBy = userId;
            license.UpdatedAt = now;

            foreach (var assignment in license.Assignments)
            {
                assignment.IsActive = false;
                assignment.UnassignedAt = now;
                assignment.UpdatedBy = userId;
                assignment.UpdatedAt = now;
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<int> CreateAssignmentAsync(
            SoftwareAssignmentEditDto model,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            if (!model.DeviceAssetId.HasValue && !model.AssignedEmployeeId.HasValue && !model.AssetLocationId.HasValue)
            {
                throw new InvalidOperationException("電腦資產、使用人或所在地點至少選擇一項。");
            }

            var license = await _db.SoftwareLicenses
                .Include(x => x.Asset)
                .Include(x => x.Assignments.Where(a => a.IsActive))
                .FirstOrDefaultAsync(x => x.AssetId == model.SoftwareLicenseId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的軟體資產。");

            if (license.Asset == null || !license.Asset.IsActive)
            {
                throw new InvalidOperationException("軟體資產已停用，無法新增使用分配。");
            }

            if (license.LicenseStatusCode == SoftwareLicenseStatusCodes.Cancelled)
            {
                throw new InvalidOperationException("已取消的授權無法新增使用分配。");
            }

            if (license.LicenseStatusCode == SoftwareLicenseStatusCodes.Expired)
            {
                throw new InvalidOperationException("已到期的授權無法新增使用分配。");
            }

            if (license.LicenseEndDate.HasValue && license.LicenseEndDate.Value.Date < DateTime.Today)
            {
                throw new InvalidOperationException("授權已到期，無法新增使用分配。");
            }

            if (license.Assignments.Count >= license.SeatCount)
            {
                throw new InvalidOperationException($"授權席次已用完，目前使用 {license.Assignments.Count}／{license.SeatCount} 席。");
            }

            await ValidateAssignmentReferencesAsync(model, cancellationToken);

            if (model.DeviceAssetId.HasValue
                && license.Assignments.Any(x => x.DeviceAssetId == model.DeviceAssetId.Value))
            {
                throw new InvalidOperationException("此授權已分配至指定電腦資產。");
            }

            var now = DateTime.UtcNow;
            var assignment = new SoftwareAssignment
            {
                SoftwareLicenseId = model.SoftwareLicenseId,
                DeviceAssetId = model.DeviceAssetId,
                AssignedEmployeeId = model.AssignedEmployeeId,
                AssetLocationId = model.AssetLocationId,
                ProjectId = model.ProjectId,
                AssignedAt = model.AssignedAt.Date,
                IsActive = true,
                Remarks = Normalize(model.Remarks),
                CreatedBy = userId,
                CreatedAt = now
            };

            _db.SoftwareAssignments.Add(assignment);
            license.LicenseStatusCode = SoftwareLicenseStatusCodes.Assigned;
            license.UpdatedBy = userId;
            license.UpdatedAt = now;

            license.Asset.AssignedEmployeeId = model.AssignedEmployeeId ?? license.Asset.AssignedEmployeeId;
            license.Asset.AssetLocationId = model.AssetLocationId ?? license.Asset.AssetLocationId;
            license.Asset.ProjectId = model.ProjectId ?? license.Asset.ProjectId;
            license.Asset.AssetStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, AssetStatusCodes.InUse, cancellationToken);
            license.Asset.UpdatedBy = userId;
            license.Asset.UpdatedAt = now;

            await _db.SaveChangesAsync(cancellationToken);
            return assignment.Id;
        }

        public async Task EndAssignmentAsync(
            int assignmentId,
            DateTime unassignedAt,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var assignment = await _db.SoftwareAssignments
                .Include(x => x.SoftwareLicense)
                .ThenInclude(x => x!.Asset)
                .FirstOrDefaultAsync(x => x.Id == assignmentId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的使用分配紀錄。");

            if (!assignment.IsActive)
            {
                throw new InvalidOperationException("使用分配已結束。");
            }

            var endDate = unassignedAt.Date;
            if (endDate < assignment.AssignedAt.Date)
            {
                throw new InvalidOperationException("解除分配日期不可早於分配日期。");
            }

            var now = DateTime.UtcNow;
            assignment.IsActive = false;
            assignment.UnassignedAt = endDate;
            assignment.UpdatedBy = userId;
            assignment.UpdatedAt = now;

            await _db.SaveChangesAsync(cancellationToken);

            var license = assignment.SoftwareLicense!;
            var remaining = await _db.SoftwareAssignments.AsNoTracking()
                .Where(x => x.SoftwareLicenseId == assignment.SoftwareLicenseId && x.IsActive)
                .OrderByDescending(x => x.AssignedAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (license.Asset != null)
            {
                license.Asset.AssignedEmployeeId = remaining?.AssignedEmployeeId;
                license.Asset.AssetLocationId = remaining?.AssetLocationId;
                license.Asset.ProjectId = remaining?.ProjectId ?? license.Asset.ProjectId;
                license.Asset.AssetStatusId = await GetRequiredCodeIdAsync(
                    AssetCodeTypes.Status,
                    remaining == null ? AssetStatusCodes.Spare : AssetStatusCodes.InUse,
                    cancellationToken);
                license.Asset.UpdatedBy = userId;
                license.Asset.UpdatedAt = now;
            }

            if (remaining == null && license.LicenseStatusCode != SoftwareLicenseStatusCodes.Cancelled)
            {
                license.LicenseStatusCode = license.LicenseEndDate.HasValue && license.LicenseEndDate.Value.Date < DateTime.Today
                    ? SoftwareLicenseStatusCodes.Expired
                    : SoftwareLicenseStatusCodes.Available;
                license.UpdatedBy = userId;
                license.UpdatedAt = now;
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task ValidateMasterReferencesAsync(
            SoftwareAssetEditDto model,
            CancellationToken cancellationToken)
        {
            if (!model.CompanyId.HasValue || !await _db.Companies.AnyAsync(x => x.Id == model.CompanyId.Value && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("所屬公司不存在或已停用。");
            }

            if (model.ProjectId.HasValue && !await _db.Projects.AnyAsync(x => x.Id == model.ProjectId.Value, cancellationToken))
            {
                throw new InvalidOperationException("專案不存在。");
            }

            if (model.VendorId.HasValue && !await _db.Vendors.AnyAsync(x => x.Id == model.VendorId.Value && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("購買廠商不存在或已停用。");
            }

            if (!IsValidLicenseType(model.LicenseTypeCode))
            {
                throw new InvalidOperationException("授權類型不正確。");
            }

            if (!IsValidLicenseStatus(model.LicenseStatusCode))
            {
                throw new InvalidOperationException("授權狀態不正確。");
            }
        }

        private async Task ValidateAssignmentReferencesAsync(
            SoftwareAssignmentEditDto model,
            CancellationToken cancellationToken)
        {
            if (model.DeviceAssetId.HasValue)
            {
                var validDevice = await _db.Assets.AnyAsync(x => x.Id == model.DeviceAssetId.Value
                    && x.IsActive
                    && x.AssetDomainCode == AssetDomainCodes.It
                    && x.AssetCategory != null
                    && x.AssetCategory.Code != "SOFTWARE", cancellationToken);
                if (!validDevice)
                {
                    throw new InvalidOperationException("指定的電腦資產不存在或已停用。");
                }
            }

            if (model.AssignedEmployeeId.HasValue
                && !await _db.Employees.AnyAsync(x => x.Id == model.AssignedEmployeeId.Value && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("指定的使用人不存在或已停用。");
            }

            if (model.AssetLocationId.HasValue
                && !await _db.CommonCodes.AnyAsync(x => x.Id == model.AssetLocationId.Value
                    && x.CodeType == AssetCodeTypes.Location
                    && x.IsActive, cancellationToken))
            {
                throw new InvalidOperationException("指定的所在地點不存在或已停用。");
            }

            if (model.ProjectId.HasValue
                && !await _db.Projects.AnyAsync(x => x.Id == model.ProjectId.Value, cancellationToken))
            {
                throw new InvalidOperationException("指定的專案不存在。");
            }
        }

        private async Task<int> GetRequiredCodeIdAsync(
            string codeType,
            string code,
            CancellationToken cancellationToken)
        {
            var id = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == codeType && x.Code == code && x.IsActive)
                .Select(x => (int?)x.Id)
                .SingleOrDefaultAsync(cancellationToken);

            return id ?? throw new InvalidOperationException($"找不到啟用中的代碼：{codeType}/{code}。");
        }

        private static void ValidateModel(SoftwareAssetEditDto model)
        {
            if (string.IsNullOrWhiteSpace(model.AssetName))
            {
                throw new InvalidOperationException("請輸入軟體名稱。");
            }

            if (model.SeatCount <= 0)
            {
                throw new InvalidOperationException("授權席次必須大於 0。");
            }

            if (model.LicenseStartDate.HasValue && model.LicenseEndDate.HasValue
                && model.LicenseEndDate.Value.Date < model.LicenseStartDate.Value.Date)
            {
                throw new InvalidOperationException("授權到期日不可早於授權開始日。");
            }

            if (model.LicenseEndDate.HasValue
                && model.LicenseEndDate.Value.Date < DateTime.Today
                && model.LicenseStatusCode is not SoftwareLicenseStatusCodes.Expired
                    and not SoftwareLicenseStatusCodes.Cancelled)
            {
                throw new InvalidOperationException("授權到期日已過，授權狀態應設定為「已到期」或「已取消」。");
            }
        }

        private static string GetAssetStatusCode(string licenseStatusCode) => licenseStatusCode switch
        {
            SoftwareLicenseStatusCodes.Assigned => AssetStatusCodes.InUse,
            SoftwareLicenseStatusCodes.Expired => AssetStatusCodes.Retired,
            SoftwareLicenseStatusCodes.Cancelled => AssetStatusCodes.Retired,
            _ => AssetStatusCodes.Spare
        };

        private static bool IsValidLicenseType(string? code)
            => code is SoftwareLicenseTypeCodes.Perpetual
                or SoftwareLicenseTypeCodes.Subscription
                or SoftwareLicenseTypeCodes.Volume
                or SoftwareLicenseTypeCodes.Saas;

        private static bool IsValidLicenseStatus(string? code)
            => code is SoftwareLicenseStatusCodes.Available
                or SoftwareLicenseStatusCodes.Assigned
                or SoftwareLicenseStatusCodes.Expired
                or SoftwareLicenseStatusCodes.Cancelled;

        private static string GetLicenseTypeName(string code) => code switch
        {
            SoftwareLicenseTypeCodes.Perpetual => "永久授權",
            SoftwareLicenseTypeCodes.Subscription => "訂閱授權",
            SoftwareLicenseTypeCodes.Volume => "大量授權",
            SoftwareLicenseTypeCodes.Saas => "雲端服務",
            _ => code
        };

        private static string GetLicenseStatusName(string code) => code switch
        {
            SoftwareLicenseStatusCodes.Available => "可分配",
            SoftwareLicenseStatusCodes.Assigned => "使用中",
            SoftwareLicenseStatusCodes.Expired => "已到期",
            SoftwareLicenseStatusCodes.Cancelled => "已取消",
            _ => code
        };

        private static string NormalizeRequired(string value) => value.Trim();

        private static string? Normalize(string? value)
        {
            var normalized = value?.Trim();
            return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
        }

        private static string? GetLastCharacters(string? value, int count)
        {
            var normalized = Normalize(value);
            if (normalized == null)
            {
                return null;
            }

            return normalized.Length <= count ? normalized : normalized[^count..];
        }
    }
}
