using System.Globalization;
using System.Net.Mail;
using System.Text.RegularExpressions;
using GTec.Application.GeneralAssets;
using GTec.Application.GeneralAssets.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.GeneralAssets
{
    /// <summary>
    /// 軟體資產匯入服務：建立暫存批次、保護授權序號、解析訂閱期間、比對主檔並轉入正式軟體資產。
    /// </summary>
    public class SoftwareAssetImportService : ISoftwareAssetImportService
    {
        private static readonly string[] SupportedDateFormats =
        {
            "yyyyMMdd", "yyyy/MM/dd", "yyyy-MM-dd", "yyyy/M/d", "yyyy-M-d"
        };

        private static readonly Regex LicensePeriodRegex = new(
            @"(?<reference>[A-Za-z0-9\-]+)\s*\(\s*(?<start>\d{4}[/-]\d{1,2}[/-]\d{1,2})\s*[-~～至]\s*(?<end>\d{4}[/-]\d{1,2}[/-]\d{1,2})\s*\)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex LicenseReferenceOnlyRegex = new(
            @"[/／](?<reference>[A-Za-z0-9\-]{6,})",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex EmailRegex = new(
            @"[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private readonly ApplicationDbContext _db;

        public SoftwareAssetImportService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<int> StageAsync(
            string sourceFileName,
            IReadOnlyCollection<SoftwareAssetImportRowInputDto> rows,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            if (rows == null || rows.Count == 0)
            {
                throw new InvalidOperationException("匯入資料不可為空白。");
            }

            var safeFileName = Path.GetFileName(sourceFileName ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(safeFileName))
            {
                safeFileName = "software-assets-import";
            }

            if (safeFileName.Length > 260)
            {
                safeFileName = safeFileName[..260];
            }

            var duplicateRowNumbers = rows
                .GroupBy(x => x.RowNumber)
                .Where(x => x.Key <= 0 || x.Count() > 1)
                .Select(x => x.Key)
                .ToHashSet();

            var duplicateAssetNos = rows
                .Select(x => Normalize(x.AssetNo))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .GroupBy(x => x!, StringComparer.OrdinalIgnoreCase)
                .Where(x => x.Count() > 1)
                .Select(x => x.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

            var batch = new SoftwareAssetImportBatch
            {
                SourceFileName = safeFileName,
                StatusCode = SoftwareAssetImportBatchStatusCodes.Staged,
                TotalRows = rows.Count,
                CreatedBy = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.SoftwareAssetImportBatches.Add(batch);
            await _db.SaveChangesAsync(cancellationToken);

            var stagedRows = new List<SoftwareAssetImportRow>(rows.Count);
            foreach (var input in rows.OrderBy(x => x.RowNumber))
            {
                stagedRows.Add(await BuildStagingRowAsync(
                    batch.Id,
                    input,
                    duplicateRowNumbers.Contains(input.RowNumber),
                    duplicateAssetNos.Contains(Normalize(input.AssetNo) ?? string.Empty),
                    cancellationToken));
            }

            batch.ReadyRows = stagedRows.Count(x => x.RowStatusCode == SoftwareAssetImportRowStatusCodes.Ready);
            batch.InvalidRows = stagedRows.Count(x => x.RowStatusCode == SoftwareAssetImportRowStatusCodes.Invalid);
            batch.StatusCode = SoftwareAssetImportBatchStatusCodes.Validated;
            batch.ValidatedAt = DateTime.UtcNow;

            _db.SoftwareAssetImportRows.AddRange(stagedRows);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return batch.Id;
        }

        public async Task<SoftwareAssetImportBatchDto?> GetBatchAsync(
            int batchId,
            CancellationToken cancellationToken = default)
        {
            var dto = await _db.SoftwareAssetImportBatches.AsNoTracking()
                .Where(x => x.Id == batchId)
                .Select(x => new SoftwareAssetImportBatchDto
                {
                    Id = x.Id,
                    SourceFileName = x.SourceFileName,
                    StatusCode = x.StatusCode,
                    TotalRows = x.TotalRows,
                    ReadyRows = x.ReadyRows,
                    InvalidRows = x.InvalidRows,
                    CreatedAt = x.CreatedAt,
                    ValidatedAt = x.ValidatedAt,
                    CompletedAt = x.CompletedAt,
                    Rows = x.Rows
                        .OrderBy(r => r.RowNumber)
                        .Select(r => new SoftwareAssetImportRowDto
                        {
                            Id = r.Id,
                            RowNumber = r.RowNumber,
                            ComputerName = r.ComputerName,
                            Brand = r.Brand,
                            ProductName = r.ProductName,
                            AssetNo = r.AssetNo,
                            InvoiceNo = r.InvoiceNo,
                            PurchaseRequestNo = r.PurchaseRequestNo,
                            PurchaseDate = r.PurchaseDate,
                            LicenseKeyLast5 = r.LicenseKeyLast5,
                            VendorName = r.VendorName,
                            AssignedUserText = r.AssignedUserText,
                            LocationText = r.LocationText,
                            SourceRemarks = r.SourceRemarks,
                            AdministratorEmail = r.AdministratorEmail,
                            ProjectNo = r.ProjectNo,
                            LicenseReferenceNo = r.LicenseReferenceNo,
                            LicenseStartDate = r.LicenseStartDate,
                            LicenseEndDate = r.LicenseEndDate,
                            LicenseTypeCode = r.LicenseTypeCode,
                            MatchedDeviceAssetId = r.MatchedDeviceAssetId,
                            MatchedVendorId = r.MatchedVendorId,
                            MatchedEmployeeId = r.MatchedEmployeeId,
                            MatchedLocationId = r.MatchedLocationId,
                            MatchedProjectId = r.MatchedProjectId,
                            RowStatusCode = r.RowStatusCode,
                            ValidationMessage = r.ValidationMessage,
                            ImportedAssetId = r.ImportedAssetId
                        })
                        .ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (dto != null)
            {
                dto.StatusName = GetBatchStatusName(dto.StatusCode);
            }

            return dto;
        }

        public async Task<IReadOnlyList<SoftwareAssetImportBatchListItemDto>> GetRecentBatchesAsync(
            int take = 20,
            CancellationToken cancellationToken = default)
        {
            var limit = Math.Clamp(take, 1, 100);
            var rows = await _db.SoftwareAssetImportBatches.AsNoTracking()
                .OrderByDescending(x => x.CreatedAt)
                .Take(limit)
                .Select(x => new SoftwareAssetImportBatchListItemDto
                {
                    Id = x.Id,
                    SourceFileName = x.SourceFileName,
                    StatusCode = x.StatusCode,
                    TotalRows = x.TotalRows,
                    ReadyRows = x.ReadyRows,
                    InvalidRows = x.InvalidRows,
                    CreatedAt = x.CreatedAt,
                    CompletedAt = x.CompletedAt
                })
                .ToListAsync(cancellationToken);

            foreach (var row in rows)
            {
                row.StatusName = GetBatchStatusName(row.StatusCode);
            }

            return rows;
        }

        public async Task<int> ImportAsync(
            int batchId,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var batch = await _db.SoftwareAssetImportBatches
                .Include(x => x.Rows)
                .FirstOrDefaultAsync(x => x.Id == batchId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的匯入批次。");

            if (batch.StatusCode == SoftwareAssetImportBatchStatusCodes.Completed)
            {
                throw new InvalidOperationException("此匯入批次已完成，不可重複匯入。");
            }

            if (batch.StatusCode == SoftwareAssetImportBatchStatusCodes.Cancelled)
            {
                throw new InvalidOperationException("此匯入批次已取消。");
            }

            if (batch.InvalidRows > 0 || batch.Rows.Any(x => x.RowStatusCode == SoftwareAssetImportRowStatusCodes.Invalid))
            {
                throw new InvalidOperationException("匯入批次仍有資料錯誤，請修正來源檔後重新上傳。");
            }

            var readyRows = batch.Rows
                .Where(x => x.RowStatusCode == SoftwareAssetImportRowStatusCodes.Ready)
                .OrderBy(x => x.RowNumber)
                .ToList();

            if (readyRows.Count == 0)
            {
                throw new InvalidOperationException("此批次沒有可匯入的資料。");
            }

            var companyId = await _db.Companies.AsNoTracking()
                .Where(x => x.CompanyCode == AssetNumberingRules.DefaultCompanyCode && x.IsActive)
                .Select(x => (int?)x.Id)
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException($"找不到啟用中的公司：{AssetNumberingRules.DefaultCompanyCode}。");

            var categoryId = await GetRequiredCodeIdAsync(AssetCodeTypes.Category, "SOFTWARE", cancellationToken);
            var inUseStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, AssetStatusCodes.InUse, cancellationToken);
            var spareStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, AssetStatusCodes.Spare, cancellationToken);
            var retiredStatusId = await GetRequiredCodeIdAsync(AssetCodeTypes.Status, AssetStatusCodes.Retired, cancellationToken);

            var now = DateTime.UtcNow;
            var importedCount = 0;
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

            foreach (var row in readyRows)
            {
                if (row.ImportedAssetId.HasValue)
                {
                    row.RowStatusCode = SoftwareAssetImportRowStatusCodes.Imported;
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(row.AssetNo)
                    && await _db.Assets.AnyAsync(x => x.AssetNo == row.AssetNo, cancellationToken))
                {
                    throw new InvalidOperationException($"第 {row.RowNumber} 列財產編號「{row.AssetNo}」已存在。");
                }

                var hasAssignmentTarget = row.MatchedDeviceAssetId.HasValue
                    || row.MatchedEmployeeId.HasValue
                    || row.MatchedLocationId.HasValue;
                var isExpired = row.LicenseEndDate.HasValue
                                && row.LicenseEndDate.Value.Date < DateTime.Today;
                var hasActiveAssignmentTarget = hasAssignmentTarget && !isExpired;

                var asset = new Asset
                {
                    AssetDomainCode = AssetDomainCodes.It,
                    AssetNo = Normalize(row.AssetNo),
                    AssetName = Normalize(row.ProductName) ?? $"軟體授權 {row.RowNumber}",
                    AssetCategoryId = categoryId,
                    AssetStatusId = isExpired
                        ? retiredStatusId
                        : hasActiveAssignmentTarget ? inUseStatusId : spareStatusId,
                    AssetLocationId = row.MatchedLocationId,
                    CompanyId = companyId,
                    ProjectId = row.MatchedProjectId,
                    AssignedEmployeeId = row.MatchedEmployeeId,
                    VendorId = row.MatchedVendorId,
                    Brand = Normalize(row.Brand),
                    Model = Normalize(row.ProductName),
                    InvoiceNo = Normalize(row.InvoiceNo),
                    PurchaseRequestNo = Normalize(row.PurchaseRequestNo),
                    PurchaseDate = row.PurchaseDate?.Date,
                    Remarks = Normalize(row.SourceRemarks),
                    IsActive = true,
                    CreatedBy = userId,
                    CreatedAt = now
                };

                _db.Assets.Add(asset);
                await _db.SaveChangesAsync(cancellationToken);

                var license = new SoftwareLicense
                {
                    AssetId = asset.Id,
                    LicenseTypeCode = string.IsNullOrWhiteSpace(row.LicenseTypeCode)
                        ? SoftwareLicenseTypeCodes.Perpetual
                        : row.LicenseTypeCode,
                    LicenseKey = row.LicenseKey,
                    LicenseKeyLast5 = row.LicenseKeyLast5,
                    AdministratorEmail = Normalize(row.AdministratorEmail),
                    LicenseReferenceNo = Normalize(row.LicenseReferenceNo),
                    SeatCount = 1,
                    LicenseStartDate = row.LicenseStartDate?.Date,
                    LicenseEndDate = row.LicenseEndDate?.Date,
                    AutoRenew = false,
                    LicenseStatusCode = isExpired
                        ? SoftwareLicenseStatusCodes.Expired
                        : hasActiveAssignmentTarget
                            ? SoftwareLicenseStatusCodes.Assigned
                            : SoftwareLicenseStatusCodes.Available,
                    Remarks = Normalize(row.SourceRemarks),
                    CreatedBy = userId,
                    CreatedAt = now
                };
                _db.SoftwareLicenses.Add(license);

                if (hasAssignmentTarget)
                {
                    var assignedAt = row.LicenseStartDate?.Date
                                     ?? row.PurchaseDate?.Date
                                     ?? now.Date;
                    var unassignedAt = isExpired ? row.LicenseEndDate?.Date : null;
                    if (unassignedAt.HasValue && assignedAt > unassignedAt.Value)
                    {
                        assignedAt = unassignedAt.Value;
                    }

                    _db.SoftwareAssignments.Add(new SoftwareAssignment
                    {
                        SoftwareLicenseId = asset.Id,
                        DeviceAssetId = row.MatchedDeviceAssetId,
                        AssignedEmployeeId = row.MatchedEmployeeId,
                        AssetLocationId = row.MatchedLocationId,
                        ProjectId = row.MatchedProjectId,
                        AssignedAt = assignedAt,
                        UnassignedAt = unassignedAt,
                        IsActive = !isExpired,
                        Remarks = Normalize(row.SourceRemarks),
                        CreatedBy = userId,
                        CreatedAt = now
                    });
                }

                row.ImportedAssetId = asset.Id;
                row.ImportedAt = now;
                row.RowStatusCode = SoftwareAssetImportRowStatusCodes.Imported;
                row.ValidationMessage = string.IsNullOrWhiteSpace(row.ValidationMessage)
                    ? "已完成匯入。"
                    : row.ValidationMessage + Environment.NewLine + "已完成匯入。";
                importedCount++;
            }

            batch.StatusCode = SoftwareAssetImportBatchStatusCodes.Completed;
            batch.CompletedAt = now;
            batch.ReadyRows = 0;
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return importedCount;
        }

        public async Task CancelAsync(
            int batchId,
            long? userId = null,
            CancellationToken cancellationToken = default)
        {
            var batch = await _db.SoftwareAssetImportBatches
                .FirstOrDefaultAsync(x => x.Id == batchId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的匯入批次。");

            if (batch.StatusCode == SoftwareAssetImportBatchStatusCodes.Completed)
            {
                throw new InvalidOperationException("已完成的匯入批次不可取消。");
            }

            batch.StatusCode = SoftwareAssetImportBatchStatusCodes.Cancelled;
            batch.Remarks = string.IsNullOrWhiteSpace(batch.Remarks)
                ? "由管理者取消。"
                : batch.Remarks + Environment.NewLine + "由管理者取消。";
            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task<SoftwareAssetImportRow> BuildStagingRowAsync(
            int batchId,
            SoftwareAssetImportRowInputDto input,
            bool duplicateRowNumber,
            bool duplicateAssetNo,
            CancellationToken cancellationToken)
        {
            var errors = new List<string>();
            var warnings = new List<string>();

            var computerName = Normalize(input.ComputerName);
            var assetNo = Normalize(input.AssetNo);
            var brand = Normalize(input.Brand);
            var productName = Normalize(input.ProductName) ?? Normalize(input.ItemName);
            var purchaseDateRaw = Normalize(input.PurchaseDate);
            var vendorName = Normalize(input.VendorName);
            var assignedUserText = Normalize(input.AssignedUserText);
            var sourceRemarks = Normalize(input.Remarks);
            var locationText = Normalize(input.LocationText)
                               ?? ExtractLeadingParenthetical(assignedUserText)
                               ?? ExtractLocationFromRemarks(sourceRemarks);
            var administratorEmail = Normalize(input.AdministratorEmail)
                                     ?? ExtractEmail(sourceRemarks);
            var projectNo = Normalize(input.ProjectNo);
            var licenseKey = Normalize(input.LicenseKey);

            if (input.RowNumber <= 0)
            {
                errors.Add("項次必須大於 0。");
            }
            else if (duplicateRowNumber)
            {
                errors.Add($"項次 {input.RowNumber} 重複。");
            }

            if (!string.IsNullOrWhiteSpace(assetNo))
            {
                if (duplicateAssetNo)
                {
                    errors.Add($"財產編號「{assetNo}」在匯入檔內重複。");
                }
                else if (await _db.Assets.AsNoTracking().AnyAsync(x => x.AssetNo == assetNo, cancellationToken))
                {
                    errors.Add($"財產編號「{assetNo}」已存在。");
                }
            }

            if (string.IsNullOrWhiteSpace(brand))
            {
                errors.Add("廠牌不可空白。");
            }

            if (string.IsNullOrWhiteSpace(productName))
            {
                errors.Add("軟體名稱／型號不可空白。");
            }

            DateTime? purchaseDate = null;
            if (!string.IsNullOrWhiteSpace(purchaseDateRaw))
            {
                if (TryParseDate(purchaseDateRaw, out var parsedPurchaseDate))
                {
                    purchaseDate = parsedPurchaseDate;
                }
                else
                {
                    errors.Add($"購買日期「{purchaseDateRaw}」格式無法辨識。");
                }
            }

            if (!string.IsNullOrWhiteSpace(administratorEmail) && !IsValidEmail(administratorEmail))
            {
                errors.Add($"管理員 Email「{administratorEmail}」格式不正確。");
            }

            var licenseReferenceNo = default(string);
            DateTime? licenseStartDate = null;
            DateTime? licenseEndDate = null;
            if (!string.IsNullOrWhiteSpace(sourceRemarks))
            {
                var match = LicensePeriodRegex.Match(sourceRemarks);
                if (match.Success)
                {
                    licenseReferenceNo = Normalize(match.Groups["reference"].Value);
                    if (TryParseDate(match.Groups["start"].Value, out var start))
                    {
                        licenseStartDate = start;
                    }
                    if (TryParseDate(match.Groups["end"].Value, out var end))
                    {
                        licenseEndDate = end;
                    }
                }
                else
                {
                    var referenceMatch = LicenseReferenceOnlyRegex.Match(sourceRemarks);
                    if (referenceMatch.Success)
                    {
                        licenseReferenceNo = Normalize(referenceMatch.Groups["reference"].Value);
                    }
                }
            }

            if (licenseStartDate.HasValue && licenseEndDate.HasValue && licenseEndDate.Value < licenseStartDate.Value)
            {
                errors.Add("授權到期日不可早於授權開始日。");
            }

            var matchedDeviceAssetId = await MatchDeviceAssetAsync(computerName, cancellationToken);
            if (!string.IsNullOrWhiteSpace(computerName) && !matchedDeviceAssetId.HasValue)
            {
                errors.Add($"找不到電腦名稱「{computerName}」對應的電腦資產。");
            }

            var matchedVendorId = await MatchVendorAsync(vendorName, cancellationToken);
            if (!string.IsNullOrWhiteSpace(vendorName) && !matchedVendorId.HasValue)
            {
                errors.Add($"找不到購買廠商「{vendorName}」對應的廠商主檔。");
            }

            var matchedEmployeeId = await MatchEmployeeAsync(assignedUserText, cancellationToken);
            if (!string.IsNullOrWhiteSpace(assignedUserText) && !matchedEmployeeId.HasValue)
            {
                warnings.Add($"使用者「{assignedUserText}」未自動對應員工主檔；匯入後可於軟體資產明細補充使用分配。");
            }

            var matchedLocationId = await MatchLocationAsync(locationText, cancellationToken);
            if (!string.IsNullOrWhiteSpace(locationText) && !matchedLocationId.HasValue)
            {
                warnings.Add($"所在地點「{locationText}」未自動對應所在地點代碼；匯入後可於軟體資產明細補充使用分配。");
            }

            var matchedProjectId = await MatchProjectAsync(projectNo, cancellationToken);
            if (!string.IsNullOrWhiteSpace(projectNo) && !matchedProjectId.HasValue)
            {
                errors.Add($"找不到專案編號「{projectNo}」。");
            }

            var licenseTypeCode = licenseEndDate.HasValue
                ? SoftwareLicenseTypeCodes.Subscription
                : SoftwareLicenseTypeCodes.Perpetual;

            var validationMessages = errors
                .Concat(warnings.Select(x => "提醒：" + x))
                .ToList();

            return new SoftwareAssetImportRow
            {
                BatchId = batchId,
                RowNumber = input.RowNumber,
                ComputerName = computerName,
                Brand = brand,
                ProductName = productName,
                AssetNo = assetNo,
                InvoiceNo = Normalize(input.InvoiceNo),
                PurchaseRequestNo = Normalize(input.PurchaseRequestNo),
                PurchaseDateRaw = purchaseDateRaw,
                PurchaseDate = purchaseDate,
                ItemName = Normalize(input.ItemName),
                LicenseKey = licenseKey,
                LicenseKeyLast5 = GetLastCharacters(licenseKey, 5),
                VendorName = vendorName,
                AssignedUserText = assignedUserText,
                LocationText = locationText,
                SourceRemarks = sourceRemarks,
                AdministratorEmail = administratorEmail,
                ProjectNo = projectNo,
                LicenseReferenceNo = licenseReferenceNo,
                LicenseStartDate = licenseStartDate,
                LicenseEndDate = licenseEndDate,
                LicenseTypeCode = licenseTypeCode,
                MatchedDeviceAssetId = matchedDeviceAssetId,
                MatchedVendorId = matchedVendorId,
                MatchedEmployeeId = matchedEmployeeId,
                MatchedLocationId = matchedLocationId,
                MatchedProjectId = matchedProjectId,
                RowStatusCode = errors.Count == 0
                    ? SoftwareAssetImportRowStatusCodes.Ready
                    : SoftwareAssetImportRowStatusCodes.Invalid,
                ValidationMessage = validationMessages.Count == 0
                    ? null
                    : string.Join(Environment.NewLine, validationMessages)
            };
        }

        private async Task<int?> MatchDeviceAssetAsync(string? computerName, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(computerName))
            {
                return null;
            }

            var ids = await _db.Assets.AsNoTracking()
                .Where(x => x.AssetDomainCode == AssetDomainCodes.It
                            && x.AssetCategory!.Code != "SOFTWARE"
                            && x.IsActive
                            && x.ComputerName != null
                            && x.ComputerName == computerName)
                .Select(x => x.Id)
                .Take(2)
                .ToListAsync(cancellationToken);

            return ids.Count == 1 ? ids[0] : null;
        }

        private async Task<int?> MatchVendorAsync(string? vendorName, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(vendorName))
            {
                return null;
            }

            var ids = await _db.Vendors.AsNoTracking()
                .Where(x => x.IsActive
                            && (x.VendorName == vendorName
                                || x.VendorName.StartsWith(vendorName)))
                .Select(x => x.Id)
                .Take(2)
                .ToListAsync(cancellationToken);

            return ids.Count == 1 ? ids[0] : null;
        }

        private async Task<int?> MatchEmployeeAsync(string? assignedUserText, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(assignedUserText))
            {
                return null;
            }

            var candidate = assignedUserText;
            var rightParenthesis = candidate.LastIndexOf(')');
            if (rightParenthesis >= 0 && rightParenthesis < candidate.Length - 1)
            {
                candidate = candidate[(rightParenthesis + 1)..].Trim();
            }

            if (string.IsNullOrWhiteSpace(candidate))
            {
                return null;
            }

            var ids = await _db.Employees.AsNoTracking()
                .Where(x => x.IsActive && x.DisplayName == candidate)
                .Select(x => x.Id)
                .Take(2)
                .ToListAsync(cancellationToken);

            return ids.Count == 1 ? ids[0] : null;
        }

        private async Task<int?> MatchLocationAsync(string? locationText, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(locationText))
            {
                return null;
            }

            var candidate = locationText.Split(new[] { '/', '／' }, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault() ?? locationText;

            var ids = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == AssetCodeTypes.Location
                            && x.IsActive
                            && (x.Code == candidate || x.Name == candidate))
                .Select(x => x.Id)
                .Take(2)
                .ToListAsync(cancellationToken);

            return ids.Count == 1 ? ids[0] : null;
        }

        private async Task<int?> MatchProjectAsync(string? projectNo, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(projectNo))
            {
                return null;
            }

            return await _db.Projects.AsNoTracking()
                .Where(x => x.ProjectNo == projectNo)
                .Select(x => (int?)x.Id)
                .SingleOrDefaultAsync(cancellationToken);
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

        private static string GetBatchStatusName(string code) => code switch
        {
            SoftwareAssetImportBatchStatusCodes.Staged => "已暫存",
            SoftwareAssetImportBatchStatusCodes.Validated => "已驗證",
            SoftwareAssetImportBatchStatusCodes.Completed => "已完成",
            SoftwareAssetImportBatchStatusCodes.Cancelled => "已取消",
            _ => code
        };

        private static string? ExtractLeadingParenthetical(string? value)
        {
            if (string.IsNullOrWhiteSpace(value) || value[0] != '(')
            {
                return null;
            }

            var end = value.IndexOf(')');
            if (end <= 1)
            {
                return null;
            }

            return Normalize(value[1..end]);
        }


        private static string? ExtractLocationFromRemarks(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var separatorIndex = value.IndexOfAny(new[] { '/', '／' });
            if (separatorIndex <= 0)
            {
                return null;
            }

            var candidate = Normalize(value[..separatorIndex]);
            if (candidate == null || candidate.Contains('@') || candidate.Length > 30)
            {
                return null;
            }

            return candidate;
        }

        private static string? ExtractEmail(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var match = EmailRegex.Match(value);
            return match.Success ? Normalize(match.Value) : null;
        }

        private static bool TryParseDate(string value, out DateTime date)
        {
            if (DateTime.TryParseExact(
                    value.Trim(),
                    SupportedDateFormats,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out date))
            {
                date = date.Date;
                return true;
            }

            if (DateTime.TryParse(value.Trim(), CultureInfo.GetCultureInfo("zh-TW"), DateTimeStyles.None, out date))
            {
                date = date.Date;
                return true;
            }

            return false;
        }

        private static bool IsValidEmail(string value)
        {
            try
            {
                return string.Equals(new MailAddress(value).Address, value, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static string? GetLastCharacters(string? value, int count)
        {
            var normalized = Normalize(value);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return null;
            }

            return normalized.Length <= count ? normalized : normalized[^count..];
        }

        private static string? Normalize(string? value)
        {
            var normalized = value?.Trim();
            return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
        }
    }
}
