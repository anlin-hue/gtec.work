using GTec.Application.GeneralAssets;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.GeneralAssets.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.GeneralAssets.Controllers
{
    [Area("GeneralAssets")]
    [Authorize(Policy = "GeneralAssets.Assets.View")]
    //[Authorize]
    [Route("GeneralAssets/[controller]/[action]")]
    public class AssetDashboardController : Controller
    {
        private static readonly string[] SupportedDomains =
        {
            AssetDomainCodes.It,
            AssetDomainCodes.General
        };

        private readonly ApplicationDbContext _db;

        public AssetDashboardController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            // 實體資產統計排除 SOFTWARE；軟體授權另依 SoftwareLicense 狀態統計，避免混用 ASSET_STATUS。
            var assetStats = await _db.Assets
                .AsNoTracking()
                .Where(x =>
                    x.IsActive &&
                    SupportedDomains.Contains(x.AssetDomainCode) &&
                    x.AssetCategory != null &&
                    x.AssetCategory.Code != "SOFTWARE")
                .GroupBy(x => new
                {
                    x.AssetDomainCode,
                    x.AssetStatusId,
                    StatusCode = x.AssetStatus!.Code,
                    StatusName = x.AssetStatus.Name
                })
                .Select(grouping => new AssetStatusStatRow
                {
                    AssetDomainCode = grouping.Key.AssetDomainCode,
                    AssetStatusId = grouping.Key.AssetStatusId,
                    StatusCode = grouping.Key.StatusCode,
                    StatusName = grouping.Key.StatusName,
                    Count = grouping.Count()
                })
                .ToListAsync(cancellationToken);

            var physicalActiveAssetCount = assetStats.Sum(x => x.Count);

            var softwareStatusStats = await _db.SoftwareLicenses
                .AsNoTracking()
                .Where(x => x.Asset != null && x.Asset.IsActive)
                .GroupBy(x => x.LicenseStatusCode)
                .Select(grouping => new
                {
                    StatusCode = grouping.Key,
                    Count = grouping.Count()
                })
                .ToListAsync(cancellationToken);

            var softwareAssetCount = softwareStatusStats.Sum(x => x.Count);
            var softwareAvailableCount = softwareStatusStats
                .Where(x => x.StatusCode == SoftwareLicenseStatusCodes.Available)
                .Sum(x => x.Count);
            var softwareAssignedCount = softwareStatusStats
                .Where(x => x.StatusCode == SoftwareLicenseStatusCodes.Assigned)
                .Sum(x => x.Count);
            var softwareExpiredCount = softwareStatusStats
                .Where(x => x.StatusCode == SoftwareLicenseStatusCodes.Expired)
                .Sum(x => x.Count);
            var softwareCancelledCount = softwareStatusStats
                .Where(x => x.StatusCode == SoftwareLicenseStatusCodes.Cancelled)
                .Sum(x => x.Count);

            var activeAssetCount = physicalActiveAssetCount + softwareAssetCount;
            var archivedAssetCount = await _db.Assets
                .AsNoTracking()
                .CountAsync(x => !x.IsActive && SupportedDomains.Contains(x.AssetDomainCode), cancellationToken);

            var statusOptions = await _db.CommonCodes
                .AsNoTracking()
                .Where(x => x.IsActive && x.CodeType == AssetCodeTypes.Status)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Id)
                .Select(x => new
                {
                    x.Id,
                    x.Code,
                    x.Name,
                    x.SortOrder
                })
                .ToListAsync(cancellationToken);

            var statusCounts = assetStats
                .GroupBy(x => new { x.AssetStatusId, x.StatusCode, x.StatusName })
                .ToDictionary(
                    grouping => grouping.Key.AssetStatusId,
                    grouping => grouping.Sum(x => x.Count));

            var statuses = statusOptions
                .Select(status => new AssetDashboardStatusItemViewModel
                {
                    StatusId = status.Id,
                    StatusCode = status.Code,
                    StatusName = status.Name,
                    Count = statusCounts.TryGetValue(status.Id, out var count) ? count : 0,
                    Percentage = physicalActiveAssetCount == 0
                        ? 0m
                        : Math.Round((statusCounts.TryGetValue(status.Id, out var statusCount) ? statusCount : 0) * 100m / physicalActiveAssetCount, 1)
                })
                .ToList();

            var domains = new[]
            {
                BuildDomainSummary(AssetDomainCodes.It, assetStats),
                BuildDomainSummary(AssetDomainCodes.General, assetStats)
            };

            var inventoryStatusStats = await _db.AssetInventories
                .AsNoTracking()
                .Where(x => SupportedDomains.Contains(x.AssetDomainCode))
                .GroupBy(x => x.Status)
                .Select(grouping => new
                {
                    Status = grouping.Key,
                    Count = grouping.Count()
                })
                .ToListAsync(cancellationToken);

            var inProgressInventoryCount = inventoryStatusStats
                .Where(x => x.Status == AssetInventoryStatusCodes.InProgress)
                .Sum(x => x.Count);
            var completedInventoryCount = inventoryStatusStats
                .Where(x => x.Status == AssetInventoryStatusCodes.Completed)
                .Sum(x => x.Count);

            var pendingInventoryItemCount = await _db.AssetInventoryItems
                .AsNoTracking()
                .CountAsync(x =>
                    x.AssetInventory != null &&
                    SupportedDomains.Contains(x.AssetInventory.AssetDomainCode) &&
                    x.AssetInventory.Status == AssetInventoryStatusCodes.InProgress &&
                    x.ResultCode == null,
                    cancellationToken);

            var unresolvedDifferenceCount = await _db.AssetInventoryItems
                .AsNoTracking()
                .CountAsync(x =>
                    x.AssetInventory != null &&
                    SupportedDomains.Contains(x.AssetInventory.AssetDomainCode) &&
                    x.ResultCode != null &&
                    x.ResultCode != AssetInventoryResultCodes.Normal &&
                    !x.IsDifferenceResolved,
                    cancellationToken);

            var today = DateTime.Today;
            var activeLoanCount = await _db.AssetLoans
                .AsNoTracking()
                .CountAsync(x =>
                    x.StatusCode == AssetLoanStatusCodes.Borrowed &&
                    x.Asset != null &&
                    SupportedDomains.Contains(x.Asset.AssetDomainCode),
                    cancellationToken);

            var overdueLoanCount = await _db.AssetLoans
                .AsNoTracking()
                .CountAsync(x =>
                    x.StatusCode == AssetLoanStatusCodes.Borrowed &&
                    x.ExpectedReturnDate < today &&
                    x.Asset != null &&
                    SupportedDomains.Contains(x.Asset.AssetDomainCode),
                    cancellationToken);

            var returnedLoanCount = await _db.AssetLoans
                .AsNoTracking()
                .CountAsync(x =>
                    x.StatusCode == AssetLoanStatusCodes.Returned &&
                    x.Asset != null &&
                    SupportedDomains.Contains(x.Asset.AssetDomainCode),
                    cancellationToken);

            var disposalStatusStats = await _db.AssetDisposals
                .AsNoTracking()
                .Where(x => x.Asset != null && SupportedDomains.Contains(x.Asset.AssetDomainCode))
                .GroupBy(x => x.StatusCode)
                .Select(grouping => new
                {
                    StatusCode = grouping.Key,
                    Count = grouping.Count()
                })
                .ToListAsync(cancellationToken);

            var pendingDisposalCount = disposalStatusStats
                .Where(x => x.StatusCode == AssetDisposalStatusCodes.Requested)
                .Sum(x => x.Count);
            var completedDisposalCount = disposalStatusStats
                .Where(x => x.StatusCode == AssetDisposalStatusCodes.Completed)
                .Sum(x => x.Count);
            var cancelledDisposalCount = disposalStatusStats
                .Where(x => x.StatusCode == AssetDisposalStatusCodes.Cancelled)
                .Sum(x => x.Count);

            var recentInventories = await _db.AssetInventories
                .AsNoTracking()
                .Where(x => SupportedDomains.Contains(x.AssetDomainCode))
                .OrderByDescending(x => x.InventoryDate)
                .ThenByDescending(x => x.Id)
                .Take(5)
                .Select(x => new AssetDashboardRecentInventoryViewModel
                {
                    Id = x.Id,
                    InventoryName = x.InventoryName,
                    AssetDomainCode = x.AssetDomainCode,
                    AssetDomainName = x.AssetDomainCode,
                    InventoryDate = x.InventoryDate,
                    CompanyName = x.Company!.CompanyName,
                    Status = x.Status,
                    TotalCount = x.Items.Count,
                    CheckedCount = x.Items.Count(item => item.ResultCode != null),
                    DifferenceCount = x.Items.Count(item => item.ResultCode != null && item.ResultCode != AssetInventoryResultCodes.Normal),
                    UnresolvedDifferenceCount = x.Items.Count(item => item.ResultCode != null && item.ResultCode != AssetInventoryResultCodes.Normal && !item.IsDifferenceResolved)
                })
                .ToListAsync(cancellationToken);

            foreach (var inventory in recentInventories)
            {
                inventory.AssetDomainName = AssetDomainText.Name(inventory.AssetDomainCode);
            }

            var model = new AssetDashboardViewModel
            {
                ActiveAssetCount = activeAssetCount,
                ArchivedAssetCount = archivedAssetCount,
                ItAssetCount = domains.First(x => x.DomainCode == AssetDomainCodes.It).TotalCount,
                GeneralAssetCount = domains.First(x => x.DomainCode == AssetDomainCodes.General).TotalCount,
                SoftwareAssetCount = softwareAssetCount,
                SoftwareAvailableCount = softwareAvailableCount,
                SoftwareAssignedCount = softwareAssignedCount,
                SoftwareExpiredCount = softwareExpiredCount,
                SoftwareCancelledCount = softwareCancelledCount,
                InProgressInventoryCount = inProgressInventoryCount,
                CompletedInventoryCount = completedInventoryCount,
                PendingInventoryItemCount = pendingInventoryItemCount,
                UnresolvedDifferenceCount = unresolvedDifferenceCount,
                ActiveLoanCount = activeLoanCount,
                OverdueLoanCount = overdueLoanCount,
                ReturnedLoanCount = returnedLoanCount,
                PendingDisposalCount = pendingDisposalCount,
                CompletedDisposalCount = completedDisposalCount,
                CancelledDisposalCount = cancelledDisposalCount,
                Domains = domains,
                Statuses = statuses,
                RecentInventories = recentInventories
            };

            return View(model);
        }

        private static AssetDashboardDomainItemViewModel BuildDomainSummary(
            string domainCode,
            IEnumerable<AssetStatusStatRow> assetStats)
        {
            var rows = assetStats.Where(x => x.AssetDomainCode == domainCode).ToList();

            return new AssetDashboardDomainItemViewModel
            {
                DomainCode = domainCode,
                DomainName = AssetDomainText.Name(domainCode),
                TotalCount = rows.Sum(x => x.Count),
                InUseCount = rows.Where(x => x.StatusCode == AssetStatusCodes.InUse).Sum(x => x.Count),
                SpareCount = rows.Where(x => x.StatusCode == AssetStatusCodes.Spare).Sum(x => x.Count),
                RepairCount = rows.Where(x => x.StatusCode == AssetStatusCodes.Repair).Sum(x => x.Count)
            };
        }

        private sealed class AssetStatusStatRow
        {
            public string AssetDomainCode { get; set; } = string.Empty;
            public int AssetStatusId { get; set; }
            public string StatusCode { get; set; } = string.Empty;
            public string StatusName { get; set; } = string.Empty;
            public int Count { get; set; }
        }
    }
}
