using GTec.Application.Common.Models;
using GTec.Application.Masters;
using GTec.Application.Masters.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Masters
{
    public class VendorService : IVendorService
    {
        private const string VendorCategoryCodeType = "VENDOR_CATEGORY";

        private readonly ApplicationDbContext _db;

        public VendorService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<VendorListItemDto>> GetPagedListAsync(VendorListFilterDto filter, CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

            var query = _db.Vendors.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    (x.VendorCode != null && x.VendorCode.Contains(keyword)) ||
                    x.VendorName.Contains(keyword) ||
                    (x.ShortName != null && x.ShortName.Contains(keyword)) ||
                    (x.VendorNameEn != null && x.VendorNameEn.Contains(keyword)) ||
                    (x.TaxIdNumber != null && x.TaxIdNumber.Contains(keyword)) ||
                    (x.BranchName != null && x.BranchName.Contains(keyword)) ||
                    (x.Phone != null && x.Phone.Contains(keyword)) ||
                    (x.Fax != null && x.Fax.Contains(keyword)) ||
                    (x.Email != null && x.Email.Contains(keyword)) ||
                    (x.Website != null && x.Website.Contains(keyword)) ||
                    (x.Address != null && x.Address.Contains(keyword)) ||
                    x.Categories.Any(c => c.IsActive && c.CategoryCode != null && c.CategoryCode.Name.Contains(keyword)));
            }

            if (filter.IsActive.HasValue)
            {
                query = query.Where(x => x.IsActive == filter.IsActive.Value);
            }
            else
            {
                query = query.Where(x => x.IsActive);
            }

            if (filter.CategoryCodeId.HasValue && filter.CategoryCodeId.Value > 0)
            {
                query = query.Where(x => x.Categories.Any(c =>
                    c.IsActive &&
                    c.CategoryCodeId == filter.CategoryCodeId.Value));
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var sortField = (filter.SortField ?? "SortOrder").Trim();
            var sortDirection = (filter.SortDirection ?? "asc").Trim().ToLowerInvariant();
            var isDescending = sortDirection == "desc";

            query = sortField switch
            {
                "VendorCode" => isDescending ? query.OrderByDescending(x => x.VendorCode) : query.OrderBy(x => x.VendorCode),
                "VendorName" => isDescending ? query.OrderByDescending(x => x.VendorName) : query.OrderBy(x => x.VendorName),
                "TaxIdNumber" => isDescending ? query.OrderByDescending(x => x.TaxIdNumber) : query.OrderBy(x => x.TaxIdNumber),
                "Email" => isDescending ? query.OrderByDescending(x => x.Email) : query.OrderBy(x => x.Email),
                "IsActive" => isDescending ? query.OrderByDescending(x => x.IsActive) : query.OrderBy(x => x.IsActive),
                "CreatedAt" => isDescending ? query.OrderByDescending(x => x.CreatedAt) : query.OrderBy(x => x.CreatedAt),
                _ => isDescending
                    ? query.OrderByDescending(x => x.SortOrder).ThenByDescending(x => x.Id)
                    : query.OrderBy(x => x.SortOrder).ThenBy(x => x.VendorName)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new VendorListItemDto
                {
                    Id = x.Id,
                    VendorCode = x.VendorCode,
                    VendorName = x.VendorName,
                    ShortName = x.ShortName,
                    VendorNameEn = x.VendorNameEn,
                    TaxIdNumber = x.TaxIdNumber,
                    BranchName = x.BranchName,
                    Phone = x.Phone,
                    Fax = x.Fax,
                    Email = x.Email,
                    Website = x.Website,
                    PostalCode = x.PostalCode,
                    Address = x.Address,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt,
                    ActiveContactCount = x.Contacts.Count(c => c.IsActive)
                })
                .ToListAsync(cancellationToken);

            await FillListCategoryNamesAsync(items, cancellationToken);
            await FillListContactNamesAsync(items, cancellationToken);

            return new PagedResult<VendorListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<VendorDetailDto?> GetDetailAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _db.Vendors
                .AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new VendorDetailDto
                {
                    Id = x.Id,
                    VendorCode = x.VendorCode,
                    VendorName = x.VendorName,
                    ShortName = x.ShortName,
                    VendorNameEn = x.VendorNameEn,
                    TaxIdNumber = x.TaxIdNumber,
                    BranchName = x.BranchName,
                    Website = x.Website,
                    PostalCode = x.PostalCode,
                    Address = x.Address,
                    Phone = x.Phone,
                    Fax = x.Fax,
                    Email = x.Email,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt,
                    Categories = x.Categories
                        .OrderByDescending(c => c.IsPrimary)
                        .ThenBy(c => c.SortOrder)
                        .ThenBy(c => c.CategoryCode != null ? c.CategoryCode.SortOrder : c.SortOrder)
                        .Select(c => new VendorCategoryListItemDto
                        {
                            Id = c.Id,
                            VendorId = c.VendorId,
                            CategoryCodeId = c.CategoryCodeId,
                            CategoryCode = c.CategoryCode != null ? c.CategoryCode.Code : string.Empty,
                            CategoryName = c.CategoryCode != null ? c.CategoryCode.Name : string.Empty,
                            IsPrimary = c.IsPrimary,
                            IsActive = c.IsActive,
                            Remark = c.Remark,
                            SortOrder = c.SortOrder
                        })
                        .ToList(),
                    Contacts = x.Contacts
                        .OrderByDescending(c => c.IsPrimary)
                        .ThenBy(c => c.SortOrder)
                        .ThenBy(c => c.ContactName)
                        .Select(c => new VendorContactListItemDto
                        {
                            Id = c.Id,
                            VendorId = c.VendorId,
                            ContactName = c.ContactName,
                            ContactNameEn = c.ContactNameEn,
                            DepartmentName = c.DepartmentName,
                            JobTitle = c.JobTitle,
                            RoleName = c.RoleName,
                            Phone = c.Phone,
                            PhoneExtension = c.PhoneExtension,
                            Mobile = c.Mobile,
                            Fax = c.Fax,
                            Email = c.Email,
                            IsPrimary = c.IsPrimary,
                            IsActive = c.IsActive,
                            Remark = c.Remark,
                            SortOrder = c.SortOrder
                        })
                        .ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<VendorEditDto?> GetEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _db.Vendors
                .AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new VendorEditDto
                {
                    Id = x.Id,
                    VendorCode = x.VendorCode,
                    VendorName = x.VendorName,
                    ShortName = x.ShortName,
                    VendorNameEn = x.VendorNameEn,
                    TaxIdNumber = x.TaxIdNumber,
                    BranchName = x.BranchName,
                    Phone = x.Phone,
                    Fax = x.Fax,
                    Email = x.Email,
                    Website = x.Website,
                    PostalCode = x.PostalCode,
                    Address = x.Address,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    SelectedCategoryIds = x.Categories
                        .Where(c => c.IsActive)
                        .OrderByDescending(c => c.IsPrimary)
                        .ThenBy(c => c.SortOrder)
                        .Select(c => c.CategoryCodeId)
                        .ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (entity == null)
            {
                return null;
            }

            entity.CategoryOptions = await GetVendorCategoryOptionsAsync(cancellationToken);
            return entity;
        }

        public async Task<IReadOnlyList<CodeOptionDto>> GetVendorCategoryOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.CommonCodes
                .AsNoTracking()
                .Where(x => x.CodeType == VendorCategoryCodeType && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .Select(x => new CodeOptionDto
                {
                    Id = x.Id,
                    Code = x.Code,
                    Name = x.Name,
                    SortOrder = x.SortOrder
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<int> CreateAsync(VendorEditDto model, CancellationToken cancellationToken = default)
        {
            var vendorName = NormalizeRequired(model.VendorName);
            var shortName = NormalizeRequired(model.ShortName);
            var vendorCode = NormalizeOptional(model.VendorCode);
            var taxIdNumber = NormalizeOptional(model.TaxIdNumber);

            await EnsureVendorCodeUniqueAsync(vendorCode, null, cancellationToken);
            await EnsureTaxIdNumberUniqueAsync(taxIdNumber, null, cancellationToken);
            var selectedCategoryIds = await NormalizeAndValidateCategoryIdsAsync(model.SelectedCategoryIds, cancellationToken);

            var entity = new Vendor
            {
                VendorCode = vendorCode,
                VendorName = vendorName,
                ShortName = shortName,
                VendorNameEn = NormalizeOptional(model.VendorNameEn),
                TaxIdNumber = taxIdNumber,
                BranchName = NormalizeOptional(model.BranchName),
                Phone = NormalizeOptional(model.Phone),
                Fax = NormalizeOptional(model.Fax),
                Email = NormalizeOptional(model.Email),
                Website = NormalizeOptional(model.Website),
                PostalCode = NormalizeOptional(model.PostalCode),
                Address = NormalizeOptional(model.Address),
                Description = NormalizeOptional(model.Description),
                SortOrder = model.SortOrder,
                IsActive = model.IsActive,
                CreatedAt = DateTime.UtcNow
            };

            var sortOrder = 0;
            foreach (var categoryId in selectedCategoryIds)
            {
                entity.Categories.Add(new VendorCategory
                {
                    CategoryCodeId = categoryId,
                    IsPrimary = sortOrder == 0,
                    SortOrder = sortOrder,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });
                sortOrder += 10;
            }

            _db.Vendors.Add(entity);
            await SaveChangesWithUniqueIndexHandlingAsync(cancellationToken);

            return entity.Id;
        }

        public async Task UpdateAsync(VendorEditDto model, CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue || model.Id.Value <= 0)
            {
                throw new InvalidOperationException("缺少廠商主檔識別碼。");
            }

            var entity = await _db.Vendors
                .Include(x => x.Categories)
                .FirstOrDefaultAsync(x => x.Id == model.Id.Value, cancellationToken);

            if (entity == null)
            {
                throw new InvalidOperationException("找不到指定的廠商資料。");
            }

            var vendorName = NormalizeRequired(model.VendorName);
            var shortName = NormalizeRequired(model.ShortName);
            var vendorCode = NormalizeOptional(model.VendorCode);
            var taxIdNumber = NormalizeOptional(model.TaxIdNumber);

            await EnsureVendorCodeUniqueAsync(vendorCode, entity.Id, cancellationToken);
            await EnsureTaxIdNumberUniqueAsync(taxIdNumber, entity.Id, cancellationToken);
            var selectedCategoryIds = await NormalizeAndValidateCategoryIdsAsync(model.SelectedCategoryIds, cancellationToken);

            entity.VendorCode = vendorCode;
            entity.VendorName = vendorName;
            entity.ShortName = shortName;
            entity.VendorNameEn = NormalizeOptional(model.VendorNameEn);
            entity.TaxIdNumber = taxIdNumber;
            entity.BranchName = NormalizeOptional(model.BranchName);
            entity.Phone = NormalizeOptional(model.Phone);
            entity.Fax = NormalizeOptional(model.Fax);
            entity.Email = NormalizeOptional(model.Email);
            entity.Website = NormalizeOptional(model.Website);
            entity.PostalCode = NormalizeOptional(model.PostalCode);
            entity.Address = NormalizeOptional(model.Address);
            entity.Description = NormalizeOptional(model.Description);
            entity.SortOrder = model.SortOrder;
            entity.IsActive = model.IsActive;
            entity.UpdatedAt = DateTime.UtcNow;

            SyncVendorCategories(entity, selectedCategoryIds);

            await SaveChangesWithUniqueIndexHandlingAsync(cancellationToken);
        }

        public async Task DeactivateAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _db.Vendors
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (entity == null)
            {
                throw new InvalidOperationException("找不到指定的廠商資料。");
            }

            entity.IsActive = false;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<VendorContactEditDto?> CreateContactModelAsync(int vendorId, CancellationToken cancellationToken = default)
        {
            var vendor = await _db.Vendors
                .AsNoTracking()
                .Where(x => x.Id == vendorId)
                .Select(x => new { x.Id, x.VendorName })
                .FirstOrDefaultAsync(cancellationToken);

            if (vendor == null)
            {
                return null;
            }

            var hasActiveContact = await _db.VendorContacts
                .AnyAsync(x => x.VendorId == vendorId && x.IsActive, cancellationToken);

            return new VendorContactEditDto
            {
                VendorId = vendor.Id,
                VendorName = vendor.VendorName,
                IsActive = true,
                IsPrimary = !hasActiveContact,
                SortOrder = 0
            };
        }

        public async Task<VendorContactEditDto?> GetContactEditAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _db.VendorContacts
                .AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new VendorContactEditDto
                {
                    Id = x.Id,
                    VendorId = x.VendorId,
                    VendorName = x.Vendor != null ? x.Vendor.VendorName : null,
                    ContactName = x.ContactName,
                    ContactNameEn = x.ContactNameEn,
                    DepartmentName = x.DepartmentName,
                    JobTitle = x.JobTitle,
                    RoleName = x.RoleName,
                    Phone = x.Phone,
                    PhoneExtension = x.PhoneExtension,
                    Mobile = x.Mobile,
                    Fax = x.Fax,
                    Email = x.Email,
                    IsPrimary = x.IsPrimary,
                    IsActive = x.IsActive,
                    Remark = x.Remark,
                    SortOrder = x.SortOrder
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<int> CreateContactAsync(VendorContactEditDto model, CancellationToken cancellationToken = default)
        {
            var vendorExists = await _db.Vendors
                .AnyAsync(x => x.Id == model.VendorId, cancellationToken);

            if (!vendorExists)
            {
                throw new InvalidOperationException("找不到指定的廠商資料。");
            }

            if (model.IsPrimary)
            {
                await ClearPrimaryContactsAsync(model.VendorId, null, cancellationToken);
            }

            var entity = new VendorContact
            {
                VendorId = model.VendorId,
                ContactName = NormalizeRequired(model.ContactName),
                ContactNameEn = NormalizeOptional(model.ContactNameEn),
                DepartmentName = NormalizeOptional(model.DepartmentName),
                JobTitle = NormalizeOptional(model.JobTitle),
                RoleName = NormalizeOptional(model.RoleName),
                Phone = NormalizeOptional(model.Phone),
                PhoneExtension = NormalizeOptional(model.PhoneExtension),
                Mobile = NormalizeOptional(model.Mobile),
                Fax = NormalizeOptional(model.Fax),
                Email = NormalizeOptional(model.Email),
                IsPrimary = model.IsPrimary,
                IsActive = model.IsActive,
                Remark = NormalizeOptional(model.Remark),
                SortOrder = model.SortOrder,
                CreatedAt = DateTime.UtcNow
            };

            _db.VendorContacts.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);

            return entity.Id;
        }

        public async Task UpdateContactAsync(VendorContactEditDto model, CancellationToken cancellationToken = default)
        {
            if (!model.Id.HasValue || model.Id.Value <= 0)
            {
                throw new InvalidOperationException("缺少聯絡人識別碼。");
            }

            var entity = await _db.VendorContacts
                .FirstOrDefaultAsync(x => x.Id == model.Id.Value, cancellationToken);

            if (entity == null)
            {
                throw new InvalidOperationException("找不到指定的聯絡人資料。");
            }

            if (model.IsPrimary)
            {
                await ClearPrimaryContactsAsync(entity.VendorId, entity.Id, cancellationToken);
            }

            entity.ContactName = NormalizeRequired(model.ContactName);
            entity.ContactNameEn = NormalizeOptional(model.ContactNameEn);
            entity.DepartmentName = NormalizeOptional(model.DepartmentName);
            entity.JobTitle = NormalizeOptional(model.JobTitle);
            entity.RoleName = NormalizeOptional(model.RoleName);
            entity.Phone = NormalizeOptional(model.Phone);
            entity.PhoneExtension = NormalizeOptional(model.PhoneExtension);
            entity.Mobile = NormalizeOptional(model.Mobile);
            entity.Fax = NormalizeOptional(model.Fax);
            entity.Email = NormalizeOptional(model.Email);
            entity.IsPrimary = model.IsPrimary;
            entity.IsActive = model.IsActive;
            entity.Remark = NormalizeOptional(model.Remark);
            entity.SortOrder = model.SortOrder;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeactivateContactAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _db.VendorContacts
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (entity == null)
            {
                throw new InvalidOperationException("找不到指定的聯絡人資料。");
            }

            entity.IsActive = false;
            entity.IsPrimary = false;
            entity.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task FillListCategoryNamesAsync(IReadOnlyList<VendorListItemDto> items, CancellationToken cancellationToken)
        {
            if (!items.Any() || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            try
            {
                var vendorIds = items.Select(x => x.Id).ToArray();
                var categoryRows = await _db.VendorCategories
                    .AsNoTracking()
                    .Where(x => vendorIds.Contains(x.VendorId) && x.IsActive)
                    .OrderByDescending(x => x.IsPrimary)
                    .ThenBy(x => x.SortOrder)
                    .ThenBy(x => x.CategoryCode != null ? x.CategoryCode.SortOrder : x.SortOrder)
                    .Select(x => new
                    {
                        x.VendorId,
                        CategoryName = x.CategoryCode != null ? x.CategoryCode.Name : string.Empty
                    })
                    .ToListAsync(cancellationToken);

                var lookup = categoryRows
                    .Where(x => !string.IsNullOrWhiteSpace(x.CategoryName))
                    .GroupBy(x => x.VendorId)
                    .ToDictionary(x => x.Key, x => (IReadOnlyList<string>)x.Select(c => c.CategoryName).ToList());

                foreach (var item in items)
                {
                    item.CategoryNames = lookup.TryGetValue(item.Id, out var categoryNames)
                        ? categoryNames
                        : Array.Empty<string>();
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
        }



        private async Task FillListContactNamesAsync(IReadOnlyList<VendorListItemDto> items, CancellationToken cancellationToken)
        {
            if (!items.Any() || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            try
            {
                var vendorIds = items.Select(x => x.Id).ToArray();
                var contactRows = await _db.VendorContacts
                    .AsNoTracking()
                    .Where(x => vendorIds.Contains(x.VendorId) && x.IsActive)
                    .OrderByDescending(x => x.IsPrimary)
                    .ThenBy(x => x.SortOrder)
                    .ThenBy(x => x.ContactName)
                    .Select(x => new
                    {
                        x.VendorId,
                        x.ContactName
                    })
                    .ToListAsync(cancellationToken);

                var lookup = contactRows
                    .Where(x => !string.IsNullOrWhiteSpace(x.ContactName))
                    .GroupBy(x => x.VendorId)
                    .ToDictionary(x => x.Key, x => (IReadOnlyList<string>)x.Select(c => c.ContactName).ToList());

                foreach (var item in items)
                {
                    item.ActiveContactNames = lookup.TryGetValue(item.Id, out var contactNames)
                        ? contactNames
                        : Array.Empty<string>();
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
        }

        private void SyncVendorCategories(Vendor vendor, IReadOnlyList<int> selectedCategoryIds)
        {
            var now = DateTime.UtcNow;
            var selectedSet = selectedCategoryIds.ToHashSet();

            foreach (var existing in vendor.Categories)
            {
                if (!selectedSet.Contains(existing.CategoryCodeId) && existing.IsActive)
                {
                    existing.IsActive = false;
                    existing.IsPrimary = false;
                    existing.UpdatedAt = now;
                }
            }

            for (var i = 0; i < selectedCategoryIds.Count; i++)
            {
                var categoryId = selectedCategoryIds[i];
                var existing = vendor.Categories.FirstOrDefault(x => x.CategoryCodeId == categoryId);

                if (existing == null)
                {
                    vendor.Categories.Add(new VendorCategory
                    {
                        VendorId = vendor.Id,
                        CategoryCodeId = categoryId,
                        IsPrimary = i == 0,
                        SortOrder = i * 10,
                        IsActive = true,
                        CreatedAt = now
                    });
                }
                else
                {
                    existing.IsPrimary = i == 0;
                    existing.SortOrder = i * 10;
                    existing.IsActive = true;
                    existing.UpdatedAt = now;
                }
            }
        }

        private async Task<IReadOnlyList<int>> NormalizeAndValidateCategoryIdsAsync(IEnumerable<int>? selectedCategoryIds, CancellationToken cancellationToken)
        {
            var ids = (selectedCategoryIds ?? Array.Empty<int>())
                .Where(x => x > 0)
                .Distinct()
                .ToList();

            if (!ids.Any())
            {
                return Array.Empty<int>();
            }

            var validIds = await _db.CommonCodes
                .Where(x => x.CodeType == VendorCategoryCodeType && x.IsActive && ids.Contains(x.Id))
                .Select(x => x.Id)
                .ToListAsync(cancellationToken);

            if (validIds.Count != ids.Count)
            {
                throw new InvalidOperationException("廠商類別資料不正確，請重新選擇。");
            }

            return ids;
        }

        private async Task ClearPrimaryContactsAsync(int vendorId, int? excludeContactId, CancellationToken cancellationToken)
        {
            var contacts = await _db.VendorContacts
                .Where(x => x.VendorId == vendorId && x.IsPrimary && (!excludeContactId.HasValue || x.Id != excludeContactId.Value))
                .ToListAsync(cancellationToken);

            foreach (var contact in contacts)
            {
                contact.IsPrimary = false;
                contact.UpdatedAt = DateTime.UtcNow;
            }
        }

        private async Task EnsureVendorCodeUniqueAsync(string? vendorCode, int? excludeId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(vendorCode))
            {
                return;
            }

            var exists = await _db.Vendors.AnyAsync(x =>
                x.VendorCode == vendorCode &&
                (!excludeId.HasValue || x.Id != excludeId.Value), cancellationToken);

            if (exists)
            {
                throw new InvalidOperationException("廠商代碼已存在，請使用其他廠商代碼。");
            }
        }

        private async Task EnsureTaxIdNumberUniqueAsync(string? taxIdNumber, int? excludeId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(taxIdNumber))
            {
                return;
            }

            var exists = await _db.Vendors.AnyAsync(x =>
                x.TaxIdNumber == taxIdNumber &&
                (!excludeId.HasValue || x.Id != excludeId.Value), cancellationToken);

            if (exists)
            {
                throw new InvalidOperationException("廠商統一編號已存在，請確認廠商資料是否已建立。");
            }
        }

        private async Task SaveChangesWithUniqueIndexHandlingAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (IsUniqueIndexViolation(ex, "UX_Vendor_VendorCode"))
            {
                throw new InvalidOperationException("廠商代碼已存在，請使用其他廠商代碼。", ex);
            }
            catch (DbUpdateException ex) when (IsUniqueIndexViolation(ex, "UX_Vendor_TaxIdNumber"))
            {
                throw new InvalidOperationException("廠商統一編號已存在，請確認廠商資料是否已建立。", ex);
            }
        }

        private static bool IsUniqueIndexViolation(DbUpdateException exception, string indexName)
        {
            var message = exception.GetBaseException().Message;
            return message.Contains(indexName, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeRequired(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException("必填欄位不可為空。");
            }

            return value.Trim();
        }

        private static string? NormalizeOptional(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
