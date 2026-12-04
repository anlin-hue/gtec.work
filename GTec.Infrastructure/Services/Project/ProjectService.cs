using GTec.Application.Common.Models;
using GTec.Application.Common.Validation;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    using ProjectEntity = GTec.Domain.Entities.Project;

    public class ProjectService : IProjectService
    {
        private const string BudgetStatusApproved = "APPROVED";
        private const string BudgetStatusLocked = "LOCKED";

        private readonly ApplicationDbContext _db;
        private readonly IProjectAmountSummaryService _amountSummaryService;

        public ProjectService(ApplicationDbContext db, IProjectAmountSummaryService amountSummaryService)
        {
            _db = db;
            _amountSummaryService = amountSummaryService;
        }

        //public async Task<PagedResult<ProjectListItemDto>> GetPagedListAsync(ProjectListFilterDto filter, CancellationToken cancellationToken = default)
        //{
        //    filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
        //    filter.PageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

        //    var query =
        //        from p in _db.Projects.AsNoTracking()
        //        join status in _db.CommonCodes.AsNoTracking() on p.ProjectStatusID equals status.Id into statusJoin
        //        from status in statusJoin.DefaultIfEmpty()
        //        join owner in _db.Vendors.AsNoTracking() on p.OwnerID equals (long?)owner.Id into ownerJoin
        //        from owner in ownerJoin.DefaultIfEmpty()
        //        join orderer in _db.Vendors.AsNoTracking() on p.OrdererID equals (long?)orderer.Id into ordererJoin
        //        from orderer in ordererJoin.DefaultIfEmpty()
        //        select new
        //        {
        //            p,
        //            statusName = status != null ? status.Name : string.Empty,
        //            ownerName = owner != null ? owner.VendorName : string.Empty,
        //            ordererName = orderer != null ? orderer.VendorName : string.Empty
        //        };

        //    if (!string.IsNullOrWhiteSpace(filter.ProjectNo))
        //    {
        //        var projectNo = filter.ProjectNo.Trim();
        //        query = query.Where(x => x.p.ProjectNo.Contains(projectNo));
        //    }

        //    if (!string.IsNullOrWhiteSpace(filter.Keyword))
        //    {
        //        var keyword = filter.Keyword.Trim();
        //        query = query.Where(x =>
        //            x.p.ProjectNo.Contains(keyword) ||
        //            x.p.ProjectNameCN.Contains(keyword) ||
        //            (x.p.ProjectNameEN != null && x.p.ProjectNameEN.Contains(keyword)) ||
        //            (x.p.ProjectDescription != null && x.p.ProjectDescription.Contains(keyword)) ||
        //            x.ownerName.Contains(keyword) ||
        //            x.ordererName.Contains(keyword));
        //    }

        //    if (!string.IsNullOrWhiteSpace(filter.Year))
        //    {
        //        var year = filter.Year.Trim();
        //        query = query.Where(x => x.p.Year == year);
        //    }

        //    if (filter.IsActive.HasValue)
        //    {
        //        query = query.Where(x => x.p.IsActive == filter.IsActive.Value);
        //    }

        //    var totalCount = await query.CountAsync(cancellationToken);

        //    var sortField = string.IsNullOrWhiteSpace(filter.SortField) ? "ProjectNo" : filter.SortField.Trim();
        //    var sortDirection = (filter.SortDirection ?? "desc").Trim().ToLowerInvariant();
        //    var isDescending = sortDirection == "desc";

        //    query = sortField switch
        //    {
        //        "ProjectNo" => isDescending ? query.OrderByDescending(x => x.p.ProjectNo) : query.OrderBy(x => x.p.ProjectNo),
        //        "ProjectName" => isDescending ? query.OrderByDescending(x => x.p.ProjectNameCN) : query.OrderBy(x => x.p.ProjectNameCN),
        //        "Year" => isDescending ? query.OrderByDescending(x => x.p.Year) : query.OrderBy(x => x.p.Year),
        //        "Owner" => isDescending ? query.OrderByDescending(x => x.ownerName) : query.OrderBy(x => x.ownerName),
        //        "Orderer" => isDescending ? query.OrderByDescending(x => x.ordererName) : query.OrderBy(x => x.ordererName),
        //        "Status" => isDescending ? query.OrderByDescending(x => x.statusName) : query.OrderBy(x => x.statusName),
        //        _ => isDescending ? query.OrderByDescending(x => x.p.Id) : query.OrderBy(x => x.p.Id)
        //    };

        //    var items = await query
        //        .Skip((filter.PageIndex - 1) * filter.PageSize)
        //        .Take(filter.PageSize)
        //        .Select(x => new ProjectListItemDto
        //        {
        //            Id = x.p.Id,
        //            ProjectNo = x.p.ProjectNo,
        //            ProjectNameCN = x.p.ProjectNameCN,
        //            ProjectNameEN = x.p.ProjectNameEN,
        //            Year = x.p.Year,
        //            OwnerName = x.ownerName,
        //            OrdererName = x.ordererName,
        //            IsActive = x.p.IsActive,
        //            StartDate = x.p.StartDate,
        //            EndDate = x.p.EndDate,
        //            ProjectStatusName = x.statusName
        //        })
        //        .ToListAsync(cancellationToken);

        //    return new PagedResult<ProjectListItemDto>
        //    {
        //        Items = items,
        //        TotalCount = totalCount,
        //        PageIndex = filter.PageIndex,
        //        PageSize = filter.PageSize
        //    };
        //}

        public async Task<PagedResult<ProjectListItemDto>> GetPagedListAsync(ProjectListFilterDto filter, CancellationToken cancellationToken = default)
        {
            filter.PageIndex = filter.PageIndex <= 0 ? 1 : filter.PageIndex;
            filter.PageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;

            var query =
                from p in _db.Projects.AsNoTracking()
                join status in _db.CommonCodes.AsNoTracking() on p.ProjectStatusID equals status.Id into statusJoin
                from status in statusJoin.DefaultIfEmpty()
                join owner in _db.Vendors.AsNoTracking() on p.OwnerID equals (long?)owner.Id into ownerJoin
                from owner in ownerJoin.DefaultIfEmpty()
                join orderer in _db.Vendors.AsNoTracking() on p.OrdererID equals (long?)orderer.Id into ordererJoin
                from orderer in ordererJoin.DefaultIfEmpty()
                join manager in _db.Employees.AsNoTracking() on p.ProjectManagerID equals (long?)manager.Id into managerJoin
                from manager in managerJoin.DefaultIfEmpty()
                join stage in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == "PROJECT_STAGE") on p.ProjectStageCode equals stage.Code into stageJoin
                from stage in stageJoin.DefaultIfEmpty()
                join bidResult in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == "PROJECT_BID_RESULT") on p.BidResultCode equals bidResult.Code into bidResultJoin
                from bidResult in bidResultJoin.DefaultIfEmpty()
                join bidConversion in _db.ProjectBidConversions.AsNoTracking().Where(x => x.IsActive) on p.Id equals bidConversion.BidProjectId into bidConversionJoin
                from bidConversion in bidConversionJoin.DefaultIfEmpty()
                join formalConversion in _db.ProjectBidConversions.AsNoTracking().Where(x => x.IsActive) on p.Id equals formalConversion.FormalProjectId into formalConversionJoin
                from formalConversion in formalConversionJoin.DefaultIfEmpty()
                join convertedFormalProject in _db.Projects.AsNoTracking() on bidConversion.FormalProjectId equals convertedFormalProject.Id into convertedFormalProjectJoin
                from convertedFormalProject in convertedFormalProjectJoin.DefaultIfEmpty()
                join sourceBidProject in _db.Projects.AsNoTracking() on formalConversion.BidProjectId equals sourceBidProject.Id into sourceBidProjectJoin
                from sourceBidProject in sourceBidProjectJoin.DefaultIfEmpty()
                select new
                {
                    p,
                    statusName = status != null ? status.Name : string.Empty,
                    ownerName = owner != null ? owner.VendorName : string.Empty,
                    ordererName = orderer != null ? orderer.VendorName : string.Empty,
                    projectManagerName = manager != null ? manager.DisplayName : string.Empty,
                    projectStageName = stage != null ? stage.Name : p.ProjectStageCode,
                    bidResultName = bidResult != null ? bidResult.Name : string.Empty,
                    bidConversionId = bidConversion != null ? (int?)bidConversion.Id : null,
                    formalConversionId = formalConversion != null ? (int?)formalConversion.Id : null,
                    convertedFormalProjectId = convertedFormalProject != null ? (int?)convertedFormalProject.Id : null,
                    convertedFormalProjectNo = convertedFormalProject != null ? convertedFormalProject.ProjectNo : null,
                    convertedFormalProjectNameCN = convertedFormalProject != null ? convertedFormalProject.ProjectNameCN : null,
                    sourceBidProjectId = sourceBidProject != null ? (int?)sourceBidProject.Id : null,
                    sourceBidProjectNo = sourceBidProject != null ? sourceBidProject.ProjectNo : null,
                    sourceBidProjectNameCN = sourceBidProject != null ? sourceBidProject.ProjectNameCN : null,
                    bidConvertedAt = bidConversion != null ? (DateTime?)bidConversion.ConvertedAt : null,
                    formalConvertedAt = formalConversion != null ? (DateTime?)formalConversion.ConvertedAt : null,
                    ownerCurrentContractAmount = _db.ProjectContracts.AsNoTracking()
                        .Where(c => c.ProjectId == p.Id
                            && c.IsActive
                            && c.DeletedAt == null
                            && c.ContractTypeCode == "OWNER"
                            && ProjectAmountSummaryRules.EffectiveContractStatusCodes.Contains(c.ContractStatusCode))
                        .Sum(c => (decimal?)(c.FinalContractAmount ?? c.ContractAmount ?? c.TotalAmount ?? c.OriginalAmount ?? 0m)) ?? 0m,
                    allCurrentContractAmount = _db.ProjectContracts.AsNoTracking()
                        .Where(c => c.ProjectId == p.Id
                            && c.IsActive
                            && c.DeletedAt == null
                            && ProjectAmountSummaryRules.EffectiveContractStatusCodes.Contains(c.ContractStatusCode))
                        .Sum(c => (decimal?)(c.FinalContractAmount ?? c.ContractAmount ?? c.TotalAmount ?? c.OriginalAmount ?? 0m)) ?? 0m,
                    currentBudgetAmount = _db.ProjectBudgetItems.AsNoTracking()
                        .Where(i => i.IsActive
                            && i.DeletedAt == null
                            && _db.ProjectBudgets.AsNoTracking()
                                .Where(b => b.ProjectId == p.Id
                                    && b.IsActive
                                    && b.DeletedAt == null
                                    && b.IsCurrent
                                    && ProjectAmountSummaryRules.EffectiveBudgetStatusCodes.Contains(b.StatusCode))
                                .OrderByDescending(b => b.BudgetVersion)
                                .ThenByDescending(b => b.BudgetDate)
                                .ThenByDescending(b => b.CreatedAt)
                                .Select(b => b.Id)
                                .Take(1)
                                .Contains(i.ProjectBudgetId))
                        .Sum(i => (decimal?)i.TotalCost) ?? 0m
                };

            if (!string.IsNullOrWhiteSpace(filter.ProjectNo))
            {
                var projectNo = filter.ProjectNo.Trim();
                query = query.Where(x => x.p.ProjectNo.Contains(projectNo));
            }

            if (!string.IsNullOrWhiteSpace(filter.Keyword))
            {
                var keyword = filter.Keyword.Trim();
                query = query.Where(x =>
                    x.p.ProjectNo.Contains(keyword) ||
                    x.p.ProjectNameCN.Contains(keyword) ||
                    (x.p.ProjectNameEN != null && x.p.ProjectNameEN.Contains(keyword)) ||
                    (x.p.ProjectDescription != null && x.p.ProjectDescription.Contains(keyword)) ||
                    (x.p.ProjectItemSummary != null && x.p.ProjectItemSummary.Contains(keyword)) ||
                    (x.p.IssueSummary != null && x.p.IssueSummary.Contains(keyword)) ||
                    (x.p.BidNo != null && x.p.BidNo.Contains(keyword)) ||
                    (x.p.BidName != null && x.p.BidName.Contains(keyword)) ||
                    (x.p.TenderAgency != null && x.p.TenderAgency.Contains(keyword)) ||
                    x.ownerName.Contains(keyword) ||
                    x.ordererName.Contains(keyword) ||
                    x.projectManagerName.Contains(keyword));
            }

            if (!string.IsNullOrWhiteSpace(filter.Year))
            {
                var year = filter.Year.Trim();
                if (year.Length == 4 && year.StartsWith("20", StringComparison.Ordinal))
                {
                    var projectNoPrefix = year.Substring(2, 2);
                    query = query.Where(x => x.p.ProjectNo.StartsWith(projectNoPrefix));
                }
                else
                {
                    query = query.Where(x => x.p.Year == year);
                }
            }

            if (filter.ProjectStatusID.HasValue)
            {
                query = query.Where(x => x.p.ProjectStatusID == filter.ProjectStatusID.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.ProjectStageCode))
            {
                var projectStageCode = filter.ProjectStageCode.Trim().ToUpperInvariant();
                query = query.Where(x => x.p.ProjectStageCode == projectStageCode);
            }

            if (!string.IsNullOrWhiteSpace(filter.ProjectKindCode))
            {
                var projectKindCode = filter.ProjectKindCode.Trim().ToUpperInvariant();
                if (projectKindCode == "BID")
                {
                    query = query.Where(x =>
                        x.p.ProjectStageCode == "BIDDING" ||
                        x.p.ProjectStageCode == "SUBMITTED" ||
                        x.p.ProjectStageCode == "AWARDED" ||
                        x.p.ProjectStageCode == "LOST" ||
                        x.p.ProjectStageCode == "CANCELLED" ||
                        x.p.ProjectStageCode == "CONVERTED");
                }
                else if (projectKindCode == "FORMAL")
                {
                    query = query.Where(x =>
                        x.p.ProjectStageCode != "BIDDING" &&
                        x.p.ProjectStageCode != "SUBMITTED" &&
                        x.p.ProjectStageCode != "AWARDED" &&
                        x.p.ProjectStageCode != "LOST" &&
                        x.p.ProjectStageCode != "CANCELLED" &&
                        x.p.ProjectStageCode != "CONVERTED");
                }
            }

            if (filter.OwnerID.HasValue)
            {
                query = query.Where(x => x.p.OwnerID == filter.OwnerID.Value);
            }

            if (filter.OrdererID.HasValue)
            {
                query = query.Where(x => x.p.OrdererID == filter.OrdererID.Value);
            }

            if (filter.BidDate.HasValue)
            {
                var bidDate = filter.BidDate.Value.Date;
                query = query.Where(x => x.p.BidDate.HasValue && x.p.BidDate.Value.Date == bidDate);
            }

            if (filter.BidDueDate.HasValue)
            {
                var bidDueDate = filter.BidDueDate.Value.Date;
                query = query.Where(x => x.p.BidDueDate.HasValue && x.p.BidDueDate.Value.Date == bidDueDate);
            }

            if (filter.BidOpeningDate.HasValue)
            {
                var bidOpeningDate = filter.BidOpeningDate.Value.Date;
                query = query.Where(x => x.p.BidOpeningDate.HasValue && x.p.BidOpeningDate.Value.Date == bidOpeningDate);
            }

            if (filter.AwardDate.HasValue)
            {
                var awardDate = filter.AwardDate.Value.Date;
                query = query.Where(x => x.p.AwardDate.HasValue && x.p.AwardDate.Value.Date == awardDate);
            }

            if (filter.AwardDateFrom.HasValue)
            {
                var awardDateFrom = filter.AwardDateFrom.Value.Date;
                query = query.Where(x => x.p.AwardDate.HasValue && x.p.AwardDate.Value.Date >= awardDateFrom);
            }

            if (filter.AwardDateTo.HasValue)
            {
                var awardDateTo = filter.AwardDateTo.Value.Date;
                query = query.Where(x => x.p.AwardDate.HasValue && x.p.AwardDate.Value.Date <= awardDateTo);
            }

            if (filter.StartDateFrom.HasValue)
            {
                var startDateFrom = filter.StartDateFrom.Value.Date;
                query = query.Where(x => x.p.StartDate.HasValue && x.p.StartDate.Value.Date >= startDateFrom);
            }

            if (filter.StartDateTo.HasValue)
            {
                var startDateTo = filter.StartDateTo.Value.Date;
                query = query.Where(x => x.p.StartDate.HasValue && x.p.StartDate.Value.Date <= startDateTo);
            }

            if (filter.EndDateFrom.HasValue)
            {
                var endDateFrom = filter.EndDateFrom.Value.Date;
                query = query.Where(x => x.p.EndDate.HasValue && x.p.EndDate.Value.Date >= endDateFrom);
            }

            if (filter.EndDateTo.HasValue)
            {
                var endDateTo = filter.EndDateTo.Value.Date;
                query = query.Where(x => x.p.EndDate.HasValue && x.p.EndDate.Value.Date <= endDateTo);
            }

            if (filter.ProgressPercentFrom.HasValue)
            {
                query = query.Where(x => x.p.ProgressPercent.HasValue && x.p.ProgressPercent.Value >= filter.ProgressPercentFrom.Value);
            }

            if (filter.ProgressPercentTo.HasValue)
            {
                query = query.Where(x => x.p.ProgressPercent.HasValue && x.p.ProgressPercent.Value <= filter.ProgressPercentTo.Value);
            }

            if (filter.IsActive.HasValue)
            {
                query = query.Where(x => x.p.IsActive == filter.IsActive.Value);
            }
            else
            {
                query = query.Where(x => x.p.IsActive);
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var sortField = string.IsNullOrWhiteSpace(filter.SortField) ? "ProjectNo" : filter.SortField.Trim();
            var sortDirection = (filter.SortDirection ?? "desc").Trim().ToLowerInvariant();
            var isDescending = sortDirection == "desc";

            query = sortField switch
            {
                "ProjectNo" => isDescending ? query.OrderByDescending(x => x.p.ProjectNo).ThenByDescending(x => x.p.Id) : query.OrderBy(x => x.p.ProjectNo).ThenBy(x => x.p.Id),
                "ProjectName" => isDescending ? query.OrderByDescending(x => x.p.ProjectNameCN) : query.OrderBy(x => x.p.ProjectNameCN),
                "Year" => isDescending ? query.OrderByDescending(x => x.p.Year) : query.OrderBy(x => x.p.Year),
                "Owner" => isDescending ? query.OrderByDescending(x => x.ownerName) : query.OrderBy(x => x.ownerName),
                "Orderer" => isDescending ? query.OrderByDescending(x => x.ordererName) : query.OrderBy(x => x.ordererName),
                "ProjectManager" => isDescending ? query.OrderByDescending(x => x.projectManagerName) : query.OrderBy(x => x.projectManagerName),
                "RevenueContractAmount" or "ContractAmountLocal" => isDescending ? query.OrderByDescending(x => x.ownerCurrentContractAmount > 0m ? x.ownerCurrentContractAmount : x.allCurrentContractAmount) : query.OrderBy(x => x.ownerCurrentContractAmount > 0m ? x.ownerCurrentContractAmount : x.allCurrentContractAmount),
                "ProgressPercent" => isDescending ? query.OrderByDescending(x => x.p.ProgressPercent) : query.OrderBy(x => x.p.ProgressPercent),
                "BudgetGrossMarginRate" or "GrossMarginRate" => isDescending ? query.OrderByDescending(x => ((x.ownerCurrentContractAmount > 0m ? x.ownerCurrentContractAmount : x.allCurrentContractAmount) == 0m ? (decimal?)null : (((x.ownerCurrentContractAmount > 0m ? x.ownerCurrentContractAmount : x.allCurrentContractAmount) - x.currentBudgetAmount) / (x.ownerCurrentContractAmount > 0m ? x.ownerCurrentContractAmount : x.allCurrentContractAmount) * 100m))) : query.OrderBy(x => ((x.ownerCurrentContractAmount > 0m ? x.ownerCurrentContractAmount : x.allCurrentContractAmount) == 0m ? (decimal?)null : (((x.ownerCurrentContractAmount > 0m ? x.ownerCurrentContractAmount : x.allCurrentContractAmount) - x.currentBudgetAmount) / (x.ownerCurrentContractAmount > 0m ? x.ownerCurrentContractAmount : x.allCurrentContractAmount) * 100m))),
                "Status" => isDescending ? query.OrderByDescending(x => x.statusName) : query.OrderBy(x => x.statusName),
                "ProjectStage" => isDescending ? query.OrderByDescending(x => x.projectStageName) : query.OrderBy(x => x.projectStageName),
                "IsActive" => isDescending ? query.OrderByDescending(x => x.p.IsActive) : query.OrderBy(x => x.p.IsActive),
                _ => query.OrderByDescending(x => x.p.ProjectNo).ThenByDescending(x => x.p.Id)
            };

            var items = await query
                .Skip((filter.PageIndex - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(x => new ProjectListItemDto
                {
                    Id = x.p.Id,
                    ProjectNo = x.p.ProjectNo,
                    ProjectNameCN = x.p.ProjectNameCN,
                    ProjectNameEN = x.p.ProjectNameEN,
                    ProjectStageCode = x.p.ProjectStageCode,
                    ProjectStageName = x.projectStageName,
                    BidNo = x.p.BidNo,
                    BidName = x.p.BidName,
                    QuotationAuthorizationStatusCode = x.p.QuotationAuthorizationStatusCode,
                    SelectedQuotationAuthorizationFormId = x.p.SelectedQuotationAuthorizationFormId,
                    TenderAgency = x.p.TenderAgency,
                    BidDate = x.p.BidDate,
                    BidDueDate = x.p.BidDueDate,
                    BidOpeningDate = x.p.BidOpeningDate,
                    BidAmount = x.p.BidAmount,
                    BidResultCode = x.p.BidResultCode,
                    BidResultName = x.bidResultName,
                    Year = x.p.Year,
                    OwnerName = x.ownerName,
                    OrdererName = x.ordererName,
                    ProjectManagerName = x.projectManagerName,
                    IsActive = x.p.IsActive,
                    StartDate = x.p.StartDate,
                    EndDate = x.p.EndDate,
                    RevenueContractAmount = x.ownerCurrentContractAmount > 0m ? x.ownerCurrentContractAmount : x.allCurrentContractAmount,
                    BudgetGrossMarginRate = (x.ownerCurrentContractAmount > 0m ? x.ownerCurrentContractAmount : x.allCurrentContractAmount) == 0m
                        ? (decimal?)null
                        : Math.Round(((x.ownerCurrentContractAmount > 0m ? x.ownerCurrentContractAmount : x.allCurrentContractAmount) - x.currentBudgetAmount) / (x.ownerCurrentContractAmount > 0m ? x.ownerCurrentContractAmount : x.allCurrentContractAmount) * 100m, 2),
                    ProgressPercent = x.p.ProgressPercent,
                    ProjectItemSummary = x.p.ProjectItemSummary,
                    IssueSummary = x.p.IssueSummary,
                    ProjectStatusName = x.statusName,
                    BidConversionId = x.bidConversionId ?? x.formalConversionId,
                    RelatedProjectId = x.convertedFormalProjectId ?? x.sourceBidProjectId,
                    RelatedProjectNo = x.convertedFormalProjectNo ?? x.sourceBidProjectNo,
                    RelatedProjectNameCN = x.convertedFormalProjectNameCN ?? x.sourceBidProjectNameCN,
                    ConvertedAt = x.bidConvertedAt ?? x.formalConvertedAt
                })
                .ToListAsync(cancellationToken);

            var amountSummaries = await _amountSummaryService.GetSummariesAsync(items.Select(x => x.Id), cancellationToken);
            foreach (var item in items)
            {
                item.Year = ResolveProjectYearForDisplay(item.ProjectNo, item.Year);
                if (amountSummaries.TryGetValue(item.Id, out var amountSummary))
                {
                    item.RevenueContractAmount = amountSummary.RevenueContractAmount;
                    item.BudgetGrossMarginRate = amountSummary.BudgetGrossMarginRate;
                }
            }

            return new PagedResult<ProjectListItemDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageIndex = filter.PageIndex,
                PageSize = filter.PageSize
            };
        }

        public async Task<ProjectDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            var result = await (
                from p in _db.Projects.AsNoTracking()
                join projectType in _db.CommonCodes.AsNoTracking() on p.ProjectTypeID equals projectType.Id into projectTypeJoin
                from projectType in projectTypeJoin.DefaultIfEmpty()
                join projectStatus in _db.CommonCodes.AsNoTracking() on p.ProjectStatusID equals projectStatus.Id into projectStatusJoin
                from projectStatus in projectStatusJoin.DefaultIfEmpty()
                join stage in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == "PROJECT_STAGE") on p.ProjectStageCode equals stage.Code into stageJoin
                from stage in stageJoin.DefaultIfEmpty()
                join bidResult in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == "PROJECT_BID_RESULT") on p.BidResultCode equals bidResult.Code into bidResultJoin
                from bidResult in bidResultJoin.DefaultIfEmpty()
                join recognition in _db.CommonCodes.AsNoTracking() on p.RecognitionMethodID equals recognition.Id into recognitionJoin
                from recognition in recognitionJoin.DefaultIfEmpty()
                join currency in _db.Currencies.AsNoTracking() on p.OriginalCurrencyID equals (int?)currency.Id into currencyJoin
                from currency in currencyJoin.DefaultIfEmpty()
                join manager in _db.Employees.AsNoTracking() on p.ProjectManagerID equals (long?)manager.Id into managerJoin
                from manager in managerJoin.DefaultIfEmpty()
                where p.Id == id
                select new ProjectDto
                {
                    Id = p.Id,
                    ProjectNo = p.ProjectNo,
                    ProjectNameCN = p.ProjectNameCN,
                    ProjectNameEN = p.ProjectNameEN,
                    ProjectDescription = p.ProjectDescription,
                    CoverProjectPhotoId = p.CoverProjectPhotoId,
                    ProjectStageCode = p.ProjectStageCode,
                    ProjectStageName = stage != null ? stage.Name : p.ProjectStageCode,
                    BidNo = p.BidNo,
                    BidName = p.BidName,
                    QuotationAuthorizationStatusCode = p.QuotationAuthorizationStatusCode,
                    SelectedQuotationAuthorizationFormId = p.SelectedQuotationAuthorizationFormId,
                    TenderAgency = p.TenderAgency,
                    BidDate = p.BidDate,
                    BidDueDate = p.BidDueDate,
                    BidOpeningDate = p.BidOpeningDate,
                    BidAmount = p.BidAmount,
                    BidResultCode = p.BidResultCode,
                    BidResultName = bidResult != null ? bidResult.Name : null,
                    LostReason = p.LostReason,
                    OwnerID = p.OwnerID,
                    OrdererID = p.OrdererID,
                    ProjectManagerID = p.ProjectManagerID,
                    SiteManagerID = p.SiteManagerID,
                    ProjectAssistantID = p.ProjectAssistantID,
                    ProjectEngineerID = p.ProjectEngineerID,
                    DepartmentID = p.DepartmentID,
                    ProjectTypeID = p.ProjectTypeID,
                    ProjectTypeName = projectType != null ? projectType.Name : null,
                    ProjectStatusID = p.ProjectStatusID,
                    ProjectStatusName = projectStatus != null ? projectStatus.Name : null,
                    RecognitionMethodID = p.RecognitionMethodID,
                    RecognitionMethodName = recognition != null ? recognition.Name : null,
                    Capacity = p.Capacity,
                    CapacityUnit = p.CapacityUnit,
                    City = p.City,
                    District = p.District,
                    Country = p.Country,
                    Address = p.Address,
                    Latitude = p.Latitude,
                    Longitude = p.Longitude,
                    StartDate = p.StartDate,
                    EndDate = p.EndDate,
                    ContractStartDate = p.ContractStartDate,
                    ContractEndDate = p.ContractEndDate,
                    WarrantyStartDate = p.WarrantyStartDate,
                    WarrantyEndDate = p.WarrantyEndDate,
                    AwardDate = p.AwardDate,
                    KickoffDate = p.KickoffDate,
                    ActualCompletionDate = p.ActualCompletionDate,
                    AcceptanceDate = p.AcceptanceDate,
                    CloseDate = p.CloseDate,
                    LatestRevisionDate = p.LatestRevisionDate,
                    DurationDays = p.DurationDays,
                    BudgetAmount = p.BudgetAmount,
                    ContractAmountOrig = p.ContractAmountOrig,
                    ContractAmountLocal = null,
                    OriginalCurrencyID = p.OriginalCurrencyID,
                    OriginalCurrencyName = currency != null ? currency.CurrencyName : null,
                    ExchangeRate = p.ExchangeRate,
                    GrossMarginRate = p.GrossMarginRate,
                    LegacyGrossMarginRate = p.GrossMarginRate,
                    ProgressPercent = p.ProgressPercent,
                    ProjectItemSummary = p.ProjectItemSummary,
                    IssueSummary = p.IssueSummary,
                    HasTempPower = p.HasTempPower,
                    HasTempWater = p.HasTempWater,
                    HasInsurance = p.HasInsurance,
                    HasConstPermit = p.HasConstPermit,
                    Year = p.Year,
                    ProjectManagerName = manager != null ? manager.DisplayName : string.Empty,
                    IsActive = p.IsActive,
                    CreatedBy = p.CreatedBy,
                    CreatedDate = p.CreatedDate,
                    LastModifiedBy = p.LastModifiedBy,
                    LastModifiedDate = p.LastModifiedDate
                }).FirstOrDefaultAsync(cancellationToken);

            if (result != null)
            {
                result.Year = ResolveProjectYearForDisplay(result.ProjectNo, result.Year);
                var summary = await _amountSummaryService.GetSummaryAsync(result.Id, cancellationToken);
                ApplyProjectAmountSummary(result, summary);
            }

            return result;
        }

        public async Task<IReadOnlyList<ProjectStatusLogDto>> GetStatusLogsAsync(int id, int take = 100, CancellationToken cancellationToken = default)
        {
            take = Math.Clamp(take, 1, 500);
            var logs = await _db.StatusLogs.AsNoTracking()
                .Where(x => x.DocType == "PROJECT" && x.DocId == id)
                .OrderByDescending(x => x.ChangedAt)
                .Take(take)
                .ToListAsync(cancellationToken);

            var rawActorIds = logs
                .Select(x => x.ChangedById)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var numericEmployeeIds = rawActorIds
                .Select(x => long.TryParse(x, out var parsed) ? (long?)parsed : null)
                .Where(x => x.HasValue)
                .Select(x => x!.Value)
                .Distinct()
                .ToList();
            var employeeNames = numericEmployeeIds.Count == 0
                ? new Dictionary<long, string>()
                : await _db.Employees.AsNoTracking()
                    .Where(x => numericEmployeeIds.Contains(x.Id))
                    .ToDictionaryAsync(x => (long)x.Id, x => x.DisplayName, cancellationToken);

            // 舊版曾把 ASP.NET Identity UserId 寫入 ChangedById；透過 UserProfile 回查 Employee／顯示名稱，
            // 讓既有備標歷程也能顯示實際操作人，而不是只顯示「-」。
            var profileActors = rawActorIds.Count == 0
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : await _db.UserProfiles.AsNoTracking()
                    .Where(x => rawActorIds.Contains(x.UserId))
                    .Select(x => new
                    {
                        x.UserId,
                        Name = !string.IsNullOrWhiteSpace(x.DisplayNameOverride)
                            ? x.DisplayNameOverride!
                            : (x.Employee != null ? x.Employee.DisplayName : string.Empty)
                    })
                    .Where(x => x.Name != string.Empty)
                    .ToDictionaryAsync(x => x.UserId, x => x.Name, cancellationToken);

            return logs.Select(x =>
            {
                var changedByName = x.ChangedByName;
                if (string.IsNullOrWhiteSpace(changedByName) && !string.IsNullOrWhiteSpace(x.ChangedById))
                {
                    if (long.TryParse(x.ChangedById, out var employeeId) && employeeNames.TryGetValue(employeeId, out var employeeName))
                        changedByName = employeeName;
                    else if (profileActors.TryGetValue(x.ChangedById, out var profileName))
                        changedByName = profileName;
                }

                return new ProjectStatusLogDto
                {
                    Id = x.Id,
                    OldStatus = x.OldStatus,
                    NewStatus = x.NewStatus,
                    Action = x.Action,
                    StepName = x.StepName,
                    ChangedByName = changedByName,
                    ChangedAt = x.ChangedAt,
                    Remark = x.Remark
                };
            }).ToList();
        }

        public async Task<ProjectEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException($"Project not found: {id}");
            }

            var summary = await _amountSummaryService.GetSummaryAsync(entity.Id, cancellationToken);

            return new ProjectEditDto
            {
                Id = entity.Id,
                ProjectNo = entity.ProjectNo,
                ProjectNameCN = entity.ProjectNameCN,
                ProjectNameEN = entity.ProjectNameEN,
                ProjectDescription = entity.ProjectDescription,
                ProjectStageCode = entity.ProjectStageCode,
                BidNo = entity.BidNo,
                BidName = entity.BidName,
                QuotationAuthorizationStatusCode = entity.QuotationAuthorizationStatusCode,
                SelectedQuotationAuthorizationFormId = entity.SelectedQuotationAuthorizationFormId,
                TenderAgency = entity.TenderAgency,
                BidDate = entity.BidDate,
                BidDueDate = entity.BidDueDate,
                BidOpeningDate = entity.BidOpeningDate,
                BidAmount = entity.BidAmount,
                BidResultCode = entity.BidResultCode,
                LostReason = entity.LostReason,
                OwnerID = entity.OwnerID,
                OrdererID = entity.OrdererID,
                ProjectManagerID = entity.ProjectManagerID,
                SiteManagerID = entity.SiteManagerID,
                ProjectAssistantID = entity.ProjectAssistantID,
                ProjectEngineerID = entity.ProjectEngineerID,
                DepartmentID = entity.DepartmentID,
                ProjectTypeID = entity.ProjectTypeID,
                ProjectStatusID = entity.ProjectStatusID,
                RecognitionMethodID = entity.RecognitionMethodID,
                Capacity = entity.Capacity,
                CapacityUnit = entity.CapacityUnit,
                City = entity.City,
                District = entity.District,
                Country = entity.Country,
                Address = entity.Address,
                Latitude = entity.Latitude,
                Longitude = entity.Longitude,
                StartDate = entity.StartDate,
                EndDate = entity.EndDate,
                ContractStartDate = entity.ContractStartDate,
                ContractEndDate = entity.ContractEndDate,
                WarrantyStartDate = entity.WarrantyStartDate,
                WarrantyEndDate = entity.WarrantyEndDate,
                AwardDate = entity.AwardDate,
                KickoffDate = entity.KickoffDate,
                ActualCompletionDate = entity.ActualCompletionDate,
                AcceptanceDate = entity.AcceptanceDate,
                CloseDate = entity.CloseDate,
                LatestRevisionDate = entity.LatestRevisionDate,
                DurationDays = entity.DurationDays,
                BudgetAmount = entity.BudgetAmount,
                ContractAmountOrig = entity.ContractAmountOrig,
                ContractAmountLocal = entity.ContractAmountLocal,
                OriginalCurrencyID = entity.OriginalCurrencyID,
                ExchangeRate = entity.ExchangeRate,
                GrossMarginRate = summary.BudgetGrossMarginRate,
                LegacyGrossMarginRate = entity.GrossMarginRate,
                ProgressPercent = entity.ProgressPercent,
                ProjectItemSummary = entity.ProjectItemSummary,
                IssueSummary = entity.IssueSummary,
                HasTempPower = entity.HasTempPower,
                HasTempWater = entity.HasTempWater,
                HasInsurance = entity.HasInsurance,
                HasConstPermit = entity.HasConstPermit,
                Year = ResolveProjectYearForDisplay(entity.ProjectNo, entity.Year),
                IsActive = entity.IsActive,
                BudgetAmountSummary = summary.BudgetAmount,
                OriginalContractAmountSummary = summary.RevenueOriginalContractAmount,
                CurrentContractAmountSummary = summary.RevenueContractAmount,
                EffectiveContractCount = summary.EffectiveContractCount,
                CurrentBudgetItemCount = summary.CurrentBudgetItemCount,
                CurrentBudgetReference = summary.CurrentBudgetReference
            };
        }

        public async Task<int> CreateAsync(ProjectEditDto input, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var isBidCreate = string.Equals(input.ProjectStageCode, "BIDDING", StringComparison.OrdinalIgnoreCase);
            await using var numberingTransaction = isBidCreate && _db.Database.CurrentTransaction == null
                ? await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken) : null;
            if (isBidCreate)
            {
                await GTec.Infrastructure.Services.Common.NumberingCommitLock.AcquireAsync(_db, "BidProject", cancellationToken);
                var yearText = !string.IsNullOrWhiteSpace(input.Year) ? input.Year : ProjectNoYearResolver.ResolveYearOrThrow(input.ProjectNo ?? "");
                if (!int.TryParse(yearText, out var numberingYear)) throw new InvalidOperationException("Invalid project year.");
                input.ProjectNo = await GetNextBidProjectNoAsync(numberingYear, cancellationToken);
            }
            Normalize(input);
            ValidateBusinessRules(input);
            await ValidateLookupReferencesAsync(input, cancellationToken);

            var projectNo = RequireProjectNo(input.ProjectNo);
            var projectYear = ProjectNoYearResolver.ResolveYearOrThrow(projectNo);
            input.Year = projectYear;

            await EnsureProjectNoUniqueAsync(projectNo, null, cancellationToken);
            if (string.Equals(input.ProjectStageCode, "BIDDING", StringComparison.OrdinalIgnoreCase))
            {
                await EnsureBidSequenceAvailableAsync(projectNo, null, cancellationToken);
            }

            var entity = new ProjectEntity
            {
                ProjectNo = projectNo,
                ProjectNameCN = input.ProjectNameCN!,
                ProjectNameEN = input.ProjectNameEN,
                ProjectDescription = input.ProjectDescription,
                ProjectStageCode = input.ProjectStageCode,
                BidNo = input.BidNo,
                BidName = input.BidName,
                // 290：備標主檔不接受使用者直接指定報價授權狀態／投標採用版本；由版本化流程維護。
                QuotationAuthorizationStatusCode = ProjectWorkflowFormStatuses.Draft,
                SelectedQuotationAuthorizationFormId = null,
                TenderAgency = input.TenderAgency,
                BidDate = input.BidDate,
                BidDueDate = input.BidDueDate,
                BidOpeningDate = input.BidOpeningDate,
                BidAmount = input.BidAmount,
                BidResultCode = input.BidResultCode,
                LostReason = input.LostReason,
                OwnerID = input.OwnerID,
                OrdererID = input.OrdererID,
                ProjectManagerID = input.ProjectManagerID,
                SiteManagerID = input.SiteManagerID,
                ProjectAssistantID = input.ProjectAssistantID,
                ProjectEngineerID = input.ProjectEngineerID,
                DepartmentID = input.DepartmentID,
                ProjectTypeID = input.ProjectTypeID,
                ProjectStatusID = input.ProjectStatusID,
                RecognitionMethodID = input.RecognitionMethodID,
                Capacity = input.Capacity,
                CapacityUnit = input.CapacityUnit,
                City = input.City,
                District = input.District,
                Country = input.Country,
                Address = input.Address,
                Latitude = input.Latitude,
                Longitude = input.Longitude,
                StartDate = input.StartDate,
                EndDate = input.EndDate,
                ContractStartDate = input.ContractStartDate,
                ContractEndDate = input.ContractEndDate,
                WarrantyStartDate = input.WarrantyStartDate,
                WarrantyEndDate = input.WarrantyEndDate,
                AwardDate = input.AwardDate,
                KickoffDate = input.KickoffDate,
                ActualCompletionDate = input.ActualCompletionDate,
                AcceptanceDate = input.AcceptanceDate,
                CloseDate = input.CloseDate,
                LatestRevisionDate = input.LatestRevisionDate,
                DurationDays = input.DurationDays,
                // 專案主檔預算金額欄位已停用；預算金額統一由 ProjectBudget 目前有效版本統計，不再由專案新增表單寫入。
                BudgetAmount = null,
                // 專案主檔合約金額欄位已停用；合約金額統一由 ProjectContracts 統計，不再由專案新增表單寫入。
                ContractAmountOrig = null,
                ContractAmountLocal = null,
                OriginalCurrencyID = input.OriginalCurrencyID,
                ExchangeRate = input.ExchangeRate ?? 1.0m,
                // 專案主檔毛利率欄位已停用；毛利率統一由合約 / 預算統計服務即時計算，不再由專案新增表單寫入。
                GrossMarginRate = null,
                ProgressPercent = input.ProgressPercent,
                ProjectItemSummary = input.ProjectItemSummary,
                IssueSummary = input.IssueSummary,
                HasTempPower = input.HasTempPower,
                HasTempWater = input.HasTempWater,
                HasInsurance = input.HasInsurance,
                HasConstPermit = input.HasConstPermit,
                Year = projectYear,
                IsActive = input.IsActive,
                CreatedBy = currentEmployeeId,
                CreatedDate = DateTime.UtcNow,
                LastModifiedBy = currentEmployeeId,
                LastModifiedDate = DateTime.UtcNow
            };

            _db.Projects.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);
            if (IsBidStageCode(entity.ProjectStageCode))
            {
                AddProjectStatusLog(entity.Id, string.Empty, "BIDDING", "CreateBidDraft", "01 備標管理", currentEmployeeId, "建立備標主檔");
                await _db.SaveChangesAsync(cancellationToken);
            }

            await SyncCoreProjectMembersAsync(entity, currentEmployeeId, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);

            if (numberingTransaction != null) await numberingTransaction.CommitAsync(cancellationToken);
            return entity.Id;
        }

        public async Task UpdateAsync(ProjectEditDto input, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            if (!input.Id.HasValue)
            {
                throw new ArgumentException("Id is required for update.", nameof(input));
            }

            Normalize(input);
            ValidateBusinessRules(input);
            await ValidateLookupReferencesAsync(input, cancellationToken);

            var entity = await _db.Projects.FirstOrDefaultAsync(x => x.Id == input.Id.Value, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException($"Project not found: {input.Id.Value}");
            }

            if (IsBidStageCode(entity.ProjectStageCode)
                && !string.Equals(entity.ProjectStageCode, "BIDDING", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("備標案標記已投標後，備標主檔即鎖定；人員異動請由「專案人員」維護。");
            }

            var projectNo = RequireProjectNo(input.ProjectNo);
            var projectYear = ProjectNoYearResolver.ResolveYearOrThrow(projectNo);
            input.Year = projectYear;
            await EnsureProjectNoUniqueAsync(projectNo, entity.Id, cancellationToken);
            if (IsBidStageCode(input.ProjectStageCode) && !string.Equals(input.ProjectStageCode, "CONVERTED", StringComparison.OrdinalIgnoreCase))
            {
                await EnsureBidSequenceAvailableAsync(projectNo, entity.Id, cancellationToken);
            }

            entity.ProjectNo = projectNo;
            entity.ProjectNameCN = input.ProjectNameCN!;
            entity.ProjectNameEN = input.ProjectNameEN;
            entity.ProjectDescription = input.ProjectDescription;
            entity.ProjectStageCode = input.ProjectStageCode;
            entity.BidNo = input.BidNo;
            entity.BidName = input.BidName;
            // 報價授權單狀態由專用流程動作管理，不接受一般 Edit 表單回寫。
            entity.TenderAgency = input.TenderAgency;
            entity.BidDate = input.BidDate;
            entity.BidDueDate = input.BidDueDate;
            entity.BidOpeningDate = input.BidOpeningDate;
            entity.BidAmount = input.BidAmount;
            entity.BidResultCode = input.BidResultCode;
            entity.LostReason = input.LostReason;
            entity.OwnerID = input.OwnerID;
            entity.OrdererID = input.OrdererID;
            entity.ProjectManagerID = input.ProjectManagerID;
            entity.SiteManagerID = input.SiteManagerID;
            entity.ProjectAssistantID = input.ProjectAssistantID;
            entity.ProjectEngineerID = input.ProjectEngineerID;
            entity.DepartmentID = input.DepartmentID;
            entity.ProjectTypeID = input.ProjectTypeID;
            entity.ProjectStatusID = input.ProjectStatusID;
            entity.RecognitionMethodID = input.RecognitionMethodID;
            entity.Capacity = input.Capacity;
            entity.CapacityUnit = input.CapacityUnit;
            entity.City = input.City;
            entity.District = input.District;
            entity.Country = input.Country;
            entity.Address = input.Address;
            entity.Latitude = input.Latitude;
            entity.Longitude = input.Longitude;
            entity.StartDate = input.StartDate;
            entity.EndDate = input.EndDate;
            entity.ContractStartDate = input.ContractStartDate;
            entity.ContractEndDate = input.ContractEndDate;
            entity.WarrantyStartDate = input.WarrantyStartDate;
            entity.WarrantyEndDate = input.WarrantyEndDate;
            entity.AwardDate = input.AwardDate;
            entity.KickoffDate = input.KickoffDate;
            entity.ActualCompletionDate = input.ActualCompletionDate;
            entity.AcceptanceDate = input.AcceptanceDate;
            entity.CloseDate = input.CloseDate;
            entity.LatestRevisionDate = input.LatestRevisionDate;
            entity.DurationDays = input.DurationDays;
            // 專案主檔預算金額欄位已停用；更新專案主檔時保留既有舊值，不再接受表單回寫。
            // 專案主檔合約金額欄位已停用；更新專案主檔時保留既有舊值，不再接受表單回寫。
            entity.OriginalCurrencyID = input.OriginalCurrencyID;
            entity.ExchangeRate = input.ExchangeRate ?? 1.0m;
            // 專案主檔毛利率欄位已停用；更新專案時保留既有舊值，不再接受表單回寫。
            entity.ProgressPercent = input.ProgressPercent;
            entity.ProjectItemSummary = input.ProjectItemSummary;
            entity.IssueSummary = input.IssueSummary;
            entity.HasTempPower = input.HasTempPower;
            entity.HasTempWater = input.HasTempWater;
            entity.HasInsurance = input.HasInsurance;
            entity.HasConstPermit = input.HasConstPermit;
            entity.Year = projectYear;
            entity.IsActive = input.IsActive;
            entity.LastModifiedBy = currentEmployeeId;
            entity.LastModifiedDate = DateTime.UtcNow;

            await SyncCoreProjectMembersAsync(entity, currentEmployeeId, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(int id, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.Projects.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException($"Project not found: {id}");
            }

            if (IsBidStageCode(entity.ProjectStageCode))
            {
                if (!string.Equals(entity.ProjectStageCode, "BIDDING", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("備標案標記已投標後不可刪除。");

                var hasSubmittedQuotationVersion = await _db.ProjectWorkflowForms.AsNoTracking().AnyAsync(x =>
                    x.ProjectId == entity.Id
                    && x.FormTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization
                    && x.IsActive
                    && x.StatusCode != ProjectWorkflowFormStatuses.Draft, cancellationToken);
                if (hasSubmittedQuotationVersion)
                    throw new InvalidOperationException("報價授權單已有送簽／核准歷程，不可刪除備標主檔。");

                AddProjectStatusLog(entity.Id, "BIDDING", "DELETED", "DeleteBidDraft", "01 備標管理", currentEmployeeId, "備標草稿實體刪除");
                await _db.SaveChangesAsync(cancellationToken);
                var members = await _db.ProjectMembers.Where(x => x.ProjectId == entity.Id).ToListAsync(cancellationToken);
                if (members.Count > 0) _db.ProjectMembers.RemoveRange(members);
                var users = await _db.ProjectUsers.Where(x => x.ProjectId == entity.Id).ToListAsync(cancellationToken);
                if (users.Count > 0) _db.ProjectUsers.RemoveRange(users);
                await _db.SaveChangesAsync(cancellationToken);
                _db.Projects.Remove(entity);
                await _db.SaveChangesAsync(cancellationToken);
                return;
            }

            entity.IsActive = false;
            entity.LastModifiedBy = currentEmployeeId;
            entity.LastModifiedDate = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task SubmitBidAsync(int id, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await GetProjectForStageWorkflowAsync(id, cancellationToken);
            var stage = NormalizeStageCode(entity.ProjectStageCode);

            if (stage != "BIDDING")
            {
                throw new InvalidOperationException("只有備標中的案件可以標記為已投標。");
            }

            var approvedQuotation = await _db.ProjectWorkflowForms.AsNoTracking()
                .Where(x => x.ProjectId == id
                    && x.FormTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization
                    && x.IsActive && x.IsCurrent
                    && x.StatusCode == ProjectWorkflowFormStatuses.Approved)
                .OrderByDescending(x => x.VersionNo)
                .FirstOrDefaultAsync(cancellationToken);
            if (approvedQuotation == null)
            {
                throw new InvalidOperationException("正式投標前必須先完成目前版本「報價授權單」紙本核准。工程投標成本分析表為選用，不作為投標 Gate。");
            }

            entity.SelectedQuotationAuthorizationFormId = approvedQuotation.Id;
            entity.QuotationAuthorizationStatusCode = approvedQuotation.StatusCode;
            entity.ProjectStageCode = "SUBMITTED";
            entity.BidResultCode = "PENDING";
            entity.BidDate ??= DateTime.UtcNow.Date;
            TouchProject(entity, currentEmployeeId);
            AddProjectStatusLog(entity.Id, "BIDDING", "SUBMITTED", "SubmitBid", "03 標記已投標", currentEmployeeId, $"採用報價授權單 V{approvedQuotation.VersionNo:00}（{approvedQuotation.FormNo}）；工程投標成本分析表為選用。");

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<ProjectBidConversionDto?> GetBidConversionByProjectIdAsync(int projectId, CancellationToken cancellationToken = default)
        {
            return await (
                from c in _db.ProjectBidConversions.AsNoTracking()
                join bid in _db.Projects.AsNoTracking() on c.BidProjectId equals bid.Id
                join formal in _db.Projects.AsNoTracking() on c.FormalProjectId equals formal.Id
                where c.IsActive && (c.BidProjectId == projectId || c.FormalProjectId == projectId)
                select new ProjectBidConversionDto
                {
                    Id = c.Id,
                    BidProjectId = c.BidProjectId,
                    FormalProjectId = c.FormalProjectId,
                    BidProjectNo = c.BidProjectNo,
                    BidProjectNameCN = bid.ProjectNameCN,
                    FormalProjectNo = c.FormalProjectNo,
                    FormalProjectNameCN = formal.ProjectNameCN,
                    ConvertedAt = c.ConvertedAt,
                    ConvertedById = c.ConvertedById,
                    ConversionNote = c.ConversionNote,
                    IsActive = c.IsActive
                }).FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<string> GetNextBidProjectNoAsync(int year, CancellationToken cancellationToken = default)
        {
            if (year < 2000 || year > 2099)
            {
                throw new InvalidOperationException("備標專案年度必須介於 2000 至 2099。");
            }

            var yearPrefix = (year % 100).ToString("00");
            var projectNos = await _db.Projects.AsNoTracking()
                .Where(x => x.ProjectNo.StartsWith(yearPrefix))
                .Select(x => x.ProjectNo)
                .ToListAsync(cancellationToken);

            var maxSequence = 0;
            foreach (var projectNo in projectNos)
            {
                if (projectNo.Length != 6 || projectNo[0..2] != yearPrefix)
                {
                    continue;
                }

                var category = char.ToUpperInvariant(projectNo[2]);
                if (category != 'B' && category != 'D')
                {
                    continue;
                }

                if (int.TryParse(projectNo.Substring(3, 3), out var sequence) && sequence > maxSequence)
                {
                    maxSequence = sequence;
                }
            }

            var nextSequence = maxSequence + 1;
            if (nextSequence > 999)
            {
                throw new InvalidOperationException($"{year} 年度備標／正式專案流水號已超過 999。");
            }

            return $"{yearPrefix}B{nextSequence:000}";
        }

        public async Task<ProjectBidConversionEditDto> GetBidConversionForCreateAsync(int bidProjectId, CancellationToken cancellationToken = default)
        {
            var bidProject = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == bidProjectId, cancellationToken);
            if (bidProject == null)
            {
                throw new KeyNotFoundException($"Project not found: {bidProjectId}");
            }

            var stage = NormalizeStageCode(bidProject.ProjectStageCode);
            if (stage != "AWARDED")
            {
                throw new InvalidOperationException("只有已得標的備標專案可以轉正式專案。");
            }

            var bidClosingApproved = await _db.ProjectWorkflowForms.AsNoTracking().AnyAsync(x => x.ProjectId == bidProjectId && (x.FormTypeCode == ProjectWorkflowFormTypes.BidOpeningReport || x.FormTypeCode == ProjectWorkflowFormTypes.BidClosingReport) && x.StatusCode == ProjectWorkflowFormStatuses.Approved && x.IsActive, cancellationToken);
            if (!bidClosingApproved)
            {
                throw new InvalidOperationException("請先完成「開標報告」核准，才能轉正式專案。");
            }

            var alreadyConverted = await _db.ProjectBidConversions.AsNoTracking()
                .AnyAsync(x => x.IsActive && x.BidProjectId == bidProjectId, cancellationToken);
            if (alreadyConverted)
            {
                throw new InvalidOperationException("此備標專案已經建立轉正式紀錄，不能重複轉正式。");
            }

            return new ProjectBidConversionEditDto
            {
                BidProjectId = bidProject.Id,
                BidProjectNo = bidProject.ProjectNo,
                BidProjectNameCN = bidProject.ProjectNameCN,
                FormalProjectNo = BuildFormalProjectNoFromBid(bidProject.ProjectNo),
                FormalProjectNameCN = bidProject.ProjectNameCN,
                ProjectStatusID = bidProject.ProjectStatusID,
                OwnerID = bidProject.OwnerID,
                OrdererID = bidProject.OrdererID,
                ProjectManagerID = bidProject.ProjectManagerID,
                CarryCoreMembers = false,
                ContractStartDate = DateTime.UtcNow.Date,
                ContractAmountOrig = null,
                ContractAmountLocal = null
            };
        }

        public async Task<int> ConvertBidToFormalProjectAsync(ProjectBidConversionEditDto input, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            input.FormalProjectNo = input.FormalProjectNo?.Trim().ToUpperInvariant();
            input.FormalProjectNameCN = input.FormalProjectNameCN?.Trim();
            input.ConversionNote = input.ConversionNote?.Trim();

            if (input.BidProjectId <= 0)
            {
                throw new InvalidOperationException("請指定備標專案。");
            }

            if (string.IsNullOrWhiteSpace(input.FormalProjectNo) || input.FormalProjectNo.Length != 6 || !input.FormalProjectNo.All(char.IsLetterOrDigit))
            {
                throw new InvalidOperationException("正式專案編號必須為 6 碼英數字。");
            }

            if (!char.IsDigit(input.FormalProjectNo[0]) || !char.IsDigit(input.FormalProjectNo[1]))
            {
                throw new InvalidOperationException("正式專案編號前兩碼必須為西元年度後兩碼，例如 26D001 會推算為 2026。");
            }

            if (string.IsNullOrWhiteSpace(input.FormalProjectNameCN))
            {
                throw new InvalidOperationException("請輸入正式專案中文名稱。");
            }

            if (!input.ProjectStatusID.HasValue)
            {
                throw new InvalidOperationException("請選擇正式專案狀態。");
            }

            if (!input.OwnerID.HasValue || input.OwnerID.Value <= 0)
            {
                throw new InvalidOperationException("請選擇業主。");
            }

            if (!input.OrdererID.HasValue || input.OrdererID.Value <= 0)
            {
                throw new InvalidOperationException("請選擇客戶。");
            }

            if (!input.ProjectManagerID.HasValue || input.ProjectManagerID.Value <= 0)
            {
                throw new InvalidOperationException("請選擇專案經理。");
            }

            var formalProjectYear = ProjectNoYearResolver.ResolveYearOrThrow(input.FormalProjectNo, "正式專案編號");
            await EnsureProjectNoUniqueAsync(input.FormalProjectNo, null, cancellationToken);
            await EnsureCodeTypeAsync(input.ProjectStatusID, "PROJECT_STATUS", "專案狀態", cancellationToken, required: true);

            var bidProject = await _db.Projects.FirstOrDefaultAsync(x => x.Id == input.BidProjectId, cancellationToken);
            if (bidProject == null)
            {
                throw new KeyNotFoundException($"Project not found: {input.BidProjectId}");
            }

            var expectedFormalProjectNo = BuildFormalProjectNoFromBid(bidProject.ProjectNo);
            if (!string.Equals(input.FormalProjectNo, expectedFormalProjectNo, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"正式專案編號必須沿用備標流水號：{bidProject.ProjectNo} → {expectedFormalProjectNo}。");
            }

            var stage = NormalizeStageCode(bidProject.ProjectStageCode);
            if (stage != "AWARDED")
            {
                throw new InvalidOperationException("只有已得標的備標專案可以轉正式專案。");
            }

            var bidClosingApproved = await _db.ProjectWorkflowForms.AsNoTracking().AnyAsync(x => x.ProjectId == bidProject.Id && (x.FormTypeCode == ProjectWorkflowFormTypes.BidOpeningReport || x.FormTypeCode == ProjectWorkflowFormTypes.BidClosingReport) && x.StatusCode == ProjectWorkflowFormStatuses.Approved && x.IsActive, cancellationToken);
            if (!bidClosingApproved)
            {
                throw new InvalidOperationException("請先完成「開標報告」核准，才能轉正式專案。");
            }

            if (!bidProject.SelectedQuotationAuthorizationFormId.HasValue)
                throw new InvalidOperationException("找不到本次投標採用的報價授權單版本，請先確認備標投標紀錄。");

            var selectedQuotationAuthorization = await _db.ProjectWorkflowForms.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == bidProject.SelectedQuotationAuthorizationFormId.Value
                    && x.ProjectId == bidProject.Id
                    && x.FormTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization
                    && x.StatusCode == ProjectWorkflowFormStatuses.Approved
                    && x.IsActive, cancellationToken);
            if (selectedQuotationAuthorization == null)
                throw new InvalidOperationException("本次投標採用的報價授權單版本不存在或未核准，不能轉正式專案。");

            var alreadyConverted = await _db.ProjectBidConversions
                .AnyAsync(x => x.IsActive && x.BidProjectId == bidProject.Id, cancellationToken);
            if (alreadyConverted)
            {
                throw new InvalidOperationException("此備標專案已經建立轉正式紀錄，不能重複轉正式。");
            }

            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

            var now = DateTime.UtcNow;
            var formalProject = new ProjectEntity
            {
                ProjectNo = input.FormalProjectNo,
                ProjectNameCN = input.FormalProjectNameCN!,
                ProjectNameEN = bidProject.ProjectNameEN,
                ProjectDescription = bidProject.ProjectDescription,
                ProjectStageCode = "CONTRACTED",
                BidNo = bidProject.BidNo,
                BidName = bidProject.BidName,
                TenderAgency = null,
                BidDate = null,
                BidDueDate = null,
                BidOpeningDate = null,
                BidAmount = null,
                BidResultCode = null,
                LostReason = null,
                OwnerID = input.OwnerID,
                OrdererID = input.OrdererID,
                ProjectManagerID = input.ProjectManagerID,
                SiteManagerID = input.CarryCoreMembers ? bidProject.SiteManagerID : null,
                ProjectAssistantID = input.CarryCoreMembers ? bidProject.ProjectAssistantID : null,
                ProjectEngineerID = input.CarryCoreMembers ? bidProject.ProjectEngineerID : null,
                DepartmentID = bidProject.DepartmentID,
                ProjectTypeID = bidProject.ProjectTypeID,
                ProjectStatusID = input.ProjectStatusID,
                RecognitionMethodID = bidProject.RecognitionMethodID,
                Capacity = bidProject.Capacity,
                CapacityUnit = bidProject.CapacityUnit,
                City = bidProject.City,
                District = bidProject.District,
                Country = bidProject.Country,
                Address = bidProject.Address,
                Latitude = bidProject.Latitude,
                Longitude = bidProject.Longitude,
                StartDate = null,
                EndDate = null,
                ContractStartDate = input.ContractStartDate ?? now.Date,
                ContractEndDate = null,
                WarrantyStartDate = null,
                WarrantyEndDate = null,
                AwardDate = bidProject.AwardDate ?? now.Date,
                KickoffDate = null,
                ActualCompletionDate = null,
                AcceptanceDate = null,
                CloseDate = null,
                LatestRevisionDate = now.Date,
                DurationDays = null,
                // 轉正式不再帶入或寫入專案主檔預算金額；正式專案建立後由預算模組維護與統計。
                BudgetAmount = null,
                // 轉正式不再帶入或寫入專案主檔合約金額；正式專案建立後由合約模組維護與統計。
                ContractAmountOrig = null,
                ContractAmountLocal = null,
                OriginalCurrencyID = bidProject.OriginalCurrencyID,
                ExchangeRate = bidProject.ExchangeRate,
                GrossMarginRate = null,
                ProgressPercent = 0,
                ProjectItemSummary = bidProject.ProjectItemSummary,
                IssueSummary = bidProject.IssueSummary,
                HasTempPower = bidProject.HasTempPower,
                HasTempWater = bidProject.HasTempWater,
                HasInsurance = bidProject.HasInsurance,
                HasConstPermit = bidProject.HasConstPermit,
                Year = formalProjectYear,
                IsActive = true,
                CreatedBy = currentEmployeeId,
                CreatedDate = now,
                LastModifiedBy = currentEmployeeId,
                LastModifiedDate = now
            };

            _db.Projects.Add(formalProject);
            await _db.SaveChangesAsync(cancellationToken);

            _db.ProjectBidConversions.Add(new ProjectBidConversion
            {
                BidProjectId = bidProject.Id,
                FormalProjectId = formalProject.Id,
                BidProjectNo = bidProject.ProjectNo,
                FormalProjectNo = formalProject.ProjectNo,
                ConvertedAt = now,
                ConvertedById = currentEmployeeId,
                ConversionNote = input.ConversionNote,
                IsActive = true,
                CreatedAt = now,
                CreatedById = currentEmployeeId
            });

            // 得標轉正式後，自動建立正式專案的「專案授權單」草稿。
            _db.ProjectWorkflowForms.Add(new ProjectWorkflowForm
            {
                ProjectId = formalProject.Id,
                FormTypeCode = ProjectWorkflowFormTypes.ProjectAuthorization,
                FormNo = $"{formalProject.ProjectNo}-{ProjectWorkflowFormTypes.GetPrefix(ProjectWorkflowFormTypes.ProjectAuthorization)}-01",
                VersionNo = 1,
                StatusCode = ProjectWorkflowFormStatuses.Draft,
                ProjectNoSnapshot = formalProject.ProjectNo,
                ProjectNameSnapshot = formalProject.ProjectNameCN,
                OwnerIdSnapshot = formalProject.OwnerID,
                OrdererIdSnapshot = formalProject.OrdererID,
                ProjectManagerIdSnapshot = formalProject.ProjectManagerID,
                SiteManagerIdSnapshot = formalProject.SiteManagerID,
                ProjectAssistantIdSnapshot = formalProject.ProjectAssistantID,
                ProjectEngineerIdSnapshot = formalProject.ProjectEngineerID,
                AddressSnapshot = formalProject.Address,
                ContractStartDate = formalProject.ContractStartDate,
                CreatedAt = now,
                CreatedById = currentEmployeeId,
                IsActive = true
            });

            AddProjectStatusLog(bidProject.Id, "AWARDED", "CONVERTED", "ConvertBidToFormalProject", "05 轉正式專案", currentEmployeeId, $"{bidProject.ProjectNo} → {formalProject.ProjectNo}；投標採用報價授權單 V{selectedQuotationAuthorization.VersionNo:00}（{selectedQuotationAuthorization.FormNo}）");
            AddProjectStatusLog(formalProject.Id, string.Empty, ProjectWorkflowFormStatuses.Draft, "CreateProjectAuthorization", "06 專案授權單", currentEmployeeId, "得標轉正式後自動建立專案授權單草稿。");

            bidProject.ProjectStageCode = "CONVERTED";
            bidProject.BidResultCode = "AWARDED";
            bidProject.AwardDate ??= now.Date;
            TouchProject(bidProject, currentEmployeeId);

            // 轉正式時先完整繼承來源備標案既有成員與多重角色，再以正式主檔核心欄位校正主要角色。
            await CloneProjectMembersAsync(bidProject.Id, formalProject, currentEmployeeId, cancellationToken);
            await SyncCoreProjectMembersAsync(formalProject, currentEmployeeId, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return formalProject.Id;
        }

        public async Task StartExecutionAsync(int id, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await GetProjectForStageWorkflowAsync(id, cancellationToken);
            var stage = NormalizeStageCode(entity.ProjectStageCode);

            if (stage != "CONTRACTED")
            {
                throw new InvalidOperationException("只有已簽約的案件可以轉為執行中。");
            }

            entity.ProjectStageCode = "EXECUTING";
            entity.BidResultCode = "AWARDED";
            entity.AwardDate ??= DateTime.UtcNow.Date;
            entity.KickoffDate ??= DateTime.UtcNow.Date;
            entity.StartDate ??= DateTime.UtcNow.Date;
            TouchProject(entity, currentEmployeeId);

            await _db.SaveChangesAsync(cancellationToken);
        }

        private static void ApplyProjectAmountSummary(ProjectDto dto, ProjectAmountSummaryDto summary)
        {
            dto.BudgetAmountSummary = summary.BudgetAmount;
            dto.OriginalContractAmountSummary = summary.RevenueOriginalContractAmount;
            dto.CurrentContractAmountSummary = summary.RevenueContractAmount;
            dto.EffectiveContractCount = summary.EffectiveContractCount;
            dto.CurrentBudgetItemCount = summary.CurrentBudgetItemCount;
            dto.CurrentBudgetReference = summary.CurrentBudgetReference;
            dto.GrossMarginRate = summary.BudgetGrossMarginRate;
        }

        private async Task<ProjectEntity> GetProjectForStageWorkflowAsync(int id, CancellationToken cancellationToken)
        {
            var entity = await _db.Projects.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (entity == null)
            {
                throw new KeyNotFoundException($"Project not found: {id}");
            }

            return entity;
        }

        private static string NormalizeStageCode(string? stageCode)
        {
            return string.IsNullOrWhiteSpace(stageCode)
                ? "EXECUTING"
                : stageCode.Trim().ToUpperInvariant();
        }

        private static string? NormalizeReason(string? inputReason, string? currentReason)
        {
            var value = inputReason?.Trim();
            if (string.IsNullOrWhiteSpace(value))
            {
                return currentReason;
            }

            return value.Length <= 1000 ? value : value[..1000];
        }

        private static void TouchProject(ProjectEntity entity, long? currentEmployeeId)
        {
            entity.LastModifiedBy = currentEmployeeId;
            entity.LastModifiedDate = DateTime.UtcNow;
        }

        public async Task<IReadOnlyList<ProjectListItemDto>> GetActiveListAsync(CancellationToken cancellationToken = default)
        {
            var items = await (
                from p in _db.Projects.AsNoTracking()
                join status in _db.CommonCodes.AsNoTracking() on p.ProjectStatusID equals status.Id into statusJoin
                from status in statusJoin.DefaultIfEmpty()
                join manager in _db.Employees.AsNoTracking() on p.ProjectManagerID equals (long?)manager.Id into managerJoin
                from manager in managerJoin.DefaultIfEmpty()
                join stage in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == "PROJECT_STAGE") on p.ProjectStageCode equals stage.Code into stageJoin
                from stage in stageJoin.DefaultIfEmpty()
                where p.IsActive
                orderby p.ProjectNo
                select new ProjectListItemDto
                {
                    Id = p.Id,
                    ProjectNo = p.ProjectNo,
                    ProjectNameCN = p.ProjectNameCN,
                    ProjectNameEN = p.ProjectNameEN,
                    ProjectStageCode = p.ProjectStageCode,
                    ProjectStageName = stage != null ? stage.Name : p.ProjectStageCode,
                    Year = p.Year,
                    ProjectManagerName = manager != null ? manager.DisplayName : string.Empty,
                    IsActive = p.IsActive,
                    StartDate = p.StartDate,
                    EndDate = p.EndDate,
                    RevenueContractAmount = null,
                    BudgetGrossMarginRate = p.GrossMarginRate,
                    ProgressPercent = p.ProgressPercent,
                    ProjectItemSummary = p.ProjectItemSummary,
                    IssueSummary = p.IssueSummary,
                    ProjectStatusName = status != null ? status.Name : null
                }).ToListAsync(cancellationToken);

            var amountSummaries = await _amountSummaryService.GetSummariesAsync(items.Select(x => x.Id), cancellationToken);
            foreach (var item in items)
            {
                item.Year = ResolveProjectYearForDisplay(item.ProjectNo, item.Year);
                if (amountSummaries.TryGetValue(item.Id, out var amountSummary))
                {
                    item.RevenueContractAmount = amountSummary.RevenueContractAmount;
                    item.BudgetGrossMarginRate = amountSummary.BudgetGrossMarginRate;
                }
            }

            return items;
        }

        public async Task<IReadOnlyList<string>> GetProjectYearOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.Projects.AsNoTracking()
                .Where(x => x.IsActive && x.ProjectNo != null && x.ProjectNo.Length >= 2)
                .Select(x => "20" + x.ProjectNo.Substring(0, 2))
                .Distinct()
                .OrderByDescending(x => x)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetVendorLookupOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await SearchVendorLookupOptionsAsync(null, 20, cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> SearchVendorLookupOptionsAsync(string? keyword, int take = 20, CancellationToken cancellationToken = default)
        {
            take = take <= 0 ? 20 : Math.Min(take, 50);
            var normalizedKeyword = (keyword ?? string.Empty).Trim();

            var query = _db.Vendors.AsNoTracking()
                .Where(x => x.IsActive);

            if (!string.IsNullOrWhiteSpace(normalizedKeyword))
            {
                query = query.Where(x =>
                    (x.VendorCode != null && x.VendorCode.Contains(normalizedKeyword)) ||
                    x.VendorName.Contains(normalizedKeyword) ||
                    (x.VendorNameEn != null && x.VendorNameEn.Contains(normalizedKeyword)) ||
                    (x.TaxIdNumber != null && x.TaxIdNumber.Contains(normalizedKeyword)));
            }

            return await query
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.VendorName)
                .Take(take)
                .Select(x => new LookupOptionDto
                {
                    Id = x.Id,
                    Code = x.VendorCode ?? string.Empty,
                    Name = string.IsNullOrWhiteSpace(x.VendorCode)
                        ? x.VendorName
                        : x.VendorCode + " - " + x.VendorName
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<LookupOptionDto?> GetVendorLookupOptionByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            return await _db.Vendors.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new LookupOptionDto
                {
                    Id = x.Id,
                    Code = x.VendorCode ?? string.Empty,
                    Name = string.IsNullOrWhiteSpace(x.VendorCode)
                        ? x.VendorName
                        : x.VendorCode + " - " + x.VendorName
                })
                .FirstOrDefaultAsync(cancellationToken);
        }


        public async Task<IReadOnlyList<LookupOptionDto>> SearchEmployeeLookupOptionsAsync(string? keyword, int take = 20, CancellationToken cancellationToken = default)
        {
            take = take <= 0 ? 20 : Math.Min(take, 50);
            var normalizedKeyword = (keyword ?? string.Empty).Trim();

            var query = _db.Employees.AsNoTracking()
                .Where(x => x.IsActive);

            if (!string.IsNullOrWhiteSpace(normalizedKeyword))
            {
                query = query.Where(x =>
                    (x.EmployeeNo != null && x.EmployeeNo.Contains(normalizedKeyword)) ||
                    x.DisplayName.Contains(normalizedKeyword) ||
                    x.Email.Contains(normalizedKeyword) ||
                    (x.DepartmentId != null && x.DepartmentId.Contains(normalizedKeyword)) ||
                    (x.JobTitle != null && x.JobTitle.Contains(normalizedKeyword)));
            }

            return await query
                .OrderBy(x => x.DisplayName)
                .ThenBy(x => x.EmployeeNo)
                .Take(take)
                .Select(x => new LookupOptionDto
                {
                    Id = x.Id,
                    Code = x.EmployeeNo ?? string.Empty,
                    Name = string.IsNullOrWhiteSpace(x.EmployeeNo)
                        ? x.DisplayName
                        : x.DisplayName + "（" + x.EmployeeNo + "）"
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<LookupOptionDto?> GetEmployeeLookupOptionByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            return await _db.Employees.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new LookupOptionDto
                {
                    Id = x.Id,
                    Code = x.EmployeeNo ?? string.Empty,
                    Name = string.IsNullOrWhiteSpace(x.EmployeeNo)
                        ? x.DisplayName
                        : x.DisplayName + "（" + x.EmployeeNo + "）"
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> SearchDepartmentLookupOptionsAsync(string? keyword, int take = 20, CancellationToken cancellationToken = default)
        {
            take = take <= 0 ? 20 : Math.Min(take, 50);
            var normalizedKeyword = (keyword ?? string.Empty).Trim();

            var query = _db.Departments.AsNoTracking()
                .Where(x => x.IsActive);

            if (!string.IsNullOrWhiteSpace(normalizedKeyword))
            {
                query = query.Where(x =>
                    x.DepartmentCode.Contains(normalizedKeyword) ||
                    x.DepartmentName.Contains(normalizedKeyword) ||
                    (x.DepartmentNameEn != null && x.DepartmentNameEn.Contains(normalizedKeyword)) ||
                    (x.CostCenterCode != null && x.CostCenterCode.Contains(normalizedKeyword)));
            }

            return await query
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.DepartmentCode)
                .Take(take)
                .Select(x => new LookupOptionDto
                {
                    Id = x.Id,
                    Code = x.DepartmentCode,
                    Name = string.IsNullOrWhiteSpace(x.DepartmentName)
                        ? x.DepartmentCode
                        : x.DepartmentCode + " - " + x.DepartmentName
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<LookupOptionDto?> GetDepartmentLookupOptionByCodeAsync(string departmentCode, CancellationToken cancellationToken = default)
        {
            var normalizedCode = (departmentCode ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(normalizedCode))
            {
                return null;
            }

            return await _db.Departments.AsNoTracking()
                .Where(x => x.DepartmentCode == normalizedCode)
                .Select(x => new LookupOptionDto
                {
                    Id = x.Id,
                    Code = x.DepartmentCode,
                    Name = string.IsNullOrWhiteSpace(x.DepartmentName)
                        ? x.DepartmentCode
                        : x.DepartmentCode + " - " + x.DepartmentName
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetLookupOptionsAsync(string codeType, CancellationToken cancellationToken = default)
        {
            var normalizedType = (codeType ?? string.Empty).Trim().ToUpperInvariant();

            if (normalizedType == "CURRENCY")
            {
                return await _db.Currencies.AsNoTracking()
                    .Where(x => x.IsActive)
                    .OrderBy(x => x.SortOrder)
                    .ThenBy(x => x.CurrencyCode)
                    .Select(x => new LookupOptionDto
                    {
                        Id = x.Id,
                        Code = x.CurrencyCode,
                        Name = x.CurrencyCode + " - " + x.CurrencyName
                    }).ToListAsync(cancellationToken);
            }

            return await _db.CommonCodes.AsNoTracking()
                .Where(x => x.IsActive && x.CodeType == normalizedType)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .Select(x => new LookupOptionDto
                {
                    Id = x.Id,
                    Code = x.Code,
                    Name = x.Name
                }).ToListAsync(cancellationToken);
        }


        private async Task CloneProjectMembersAsync(
            int sourceProjectId,
            ProjectEntity targetProject,
            long? currentEmployeeId,
            CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var sourceMembers = await _db.ProjectMembers.AsNoTracking()
                .Where(x => x.ProjectId == sourceProjectId && x.DeletedAt == null && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);

            if (sourceMembers.Count == 0)
            {
                return;
            }

            var sourceMemberIds = sourceMembers.Select(x => x.Id).ToList();
            var sourceRoles = await _db.ProjectMemberRoles.AsNoTracking()
                .Where(x => sourceMemberIds.Contains(x.ProjectMemberId) && x.DeletedAt == null && x.IsActive)
                .OrderByDescending(x => x.IsPrimary)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);

            var targetMembers = await _db.ProjectMembers
                .Include(x => x.ProjectMemberRoles)
                .Where(x => x.ProjectId == targetProject.Id && x.DeletedAt == null)
                .ToListAsync(cancellationToken);

            foreach (var sourceMember in sourceMembers)
            {
                var sourceAssignments = sourceRoles
                    .Where(x => x.ProjectMemberId == sourceMember.Id)
                    .ToList();

                var fallbackRoleId = sourceAssignments
                    .OrderByDescending(x => x.IsPrimary)
                    .Select(x => (int?)x.MemberRoleId)
                    .FirstOrDefault() ?? sourceMember.MemberRoleId;

                var targetMember = targetMembers.FirstOrDefault(x => x.EmployeeId == sourceMember.EmployeeId);
                if (targetMember == null)
                {
                    targetMember = new ProjectMember
                    {
                        ProjectId = targetProject.Id,
                        EmployeeId = sourceMember.EmployeeId,
                        MemberRoleId = fallbackRoleId,
                        IsPrimary = sourceAssignments.Any(x => x.IsPrimary) || sourceMember.IsPrimary,
                        StartDate = targetProject.StartDate ?? sourceMember.StartDate,
                        EndDate = targetProject.EndDate ?? sourceMember.EndDate,
                        Description = string.IsNullOrWhiteSpace(sourceMember.Description)
                            ? "由來源備標案成員編制繼承。"
                            : sourceMember.Description,
                        SortOrder = sourceMember.SortOrder,
                        IsActive = true,
                        CreatedById = currentEmployeeId,
                        CreatedAt = now
                    };
                    _db.ProjectMembers.Add(targetMember);
                    targetMembers.Add(targetMember);
                }
                else
                {
                    targetMember.IsActive = true;
                    targetMember.UpdatedById = currentEmployeeId;
                    targetMember.UpdatedAt = now;
                }

                foreach (var sourceAssignment in sourceAssignments)
                {
                    var exists = targetMember.ProjectMemberRoles.Any(x =>
                        x.MemberRoleId == sourceAssignment.MemberRoleId && x.DeletedAt == null);
                    if (exists)
                    {
                        continue;
                    }

                    targetMember.ProjectMemberRoles.Add(new ProjectMemberRole
                    {
                        MemberRoleId = sourceAssignment.MemberRoleId,
                        IsPrimary = sourceAssignment.IsPrimary,
                        IsActive = true,
                        CreatedById = currentEmployeeId,
                        CreatedAt = now
                    });
                }
            }
        }

        private async Task SyncCoreProjectMembersAsync(ProjectEntity project, long? currentEmployeeId, CancellationToken cancellationToken)
        {
            var roleCodes = new[]
            {
                CoreProjectMemberRole.ProjectManager,
                CoreProjectMemberRole.SiteManager,
                CoreProjectMemberRole.Assistant,
                CoreProjectMemberRole.Engineer
            };

            var roles = await _db.CommonCodes
                .Where(x => x.CodeType == "PROJECT_MEMBER_ROLE" && roleCodes.Contains(x.Code) && x.IsActive)
                .ToDictionaryAsync(x => x.Code, x => x, cancellationToken);

            foreach (var assignment in BuildCoreProjectMemberAssignments(project))
            {
                if (!roles.TryGetValue(assignment.RoleCode, out var role))
                {
                    continue;
                }

                await SyncCoreProjectMemberAsync(
                    project,
                    role.Id,
                    assignment.EmployeeId,
                    assignment.SortOrder,
                    currentEmployeeId,
                    cancellationToken);
            }
        }

        private async Task SyncCoreProjectMemberAsync(
            ProjectEntity project,
            int memberRoleId,
            int? employeeId,
            int sortOrder,
            long? currentEmployeeId,
            CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;
            var projectMembers = await _db.ProjectMembers
                .Include(x => x.ProjectMemberRoles)
                .Where(x => x.ProjectId == project.Id && x.DeletedAt == null)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);

            foreach (var localMember in _db.ProjectMembers.Local.Where(x =>
                         x.ProjectId == project.Id &&
                         x.DeletedAt == null &&
                         projectMembers.All(y => !ReferenceEquals(y, x) && (x.Id == 0 || y.Id != x.Id))))
            {
                projectMembers.Add(localMember);
            }

            var roleAssignments = projectMembers
                .SelectMany(x => x.ProjectMemberRoles)
                .Where(x => x.MemberRoleId == memberRoleId && x.DeletedAt == null)
                .ToList();

            if (!employeeId.HasValue)
            {
                var membersAffectedByRoleRemoval = new HashSet<ProjectMember>();
                foreach (var assignment in roleAssignments.Where(x => x.IsPrimary))
                {
                    SoftDeleteProjectMemberRole(assignment, currentEmployeeId, now);
                    membersAffectedByRoleRemoval.Add(assignment.ProjectMember);
                }

                foreach (var member in membersAffectedByRoleRemoval)
                {
                    RefreshLegacyProjectMemberMirrorOrDelete(member, currentEmployeeId, now);
                }

                return;
            }

            var targetMember = projectMembers.FirstOrDefault(x => x.EmployeeId == employeeId.Value);
            if (targetMember == null)
            {
                targetMember = new ProjectMember
                {
                    ProjectId = project.Id,
                    EmployeeId = employeeId.Value,
                    MemberRoleId = memberRoleId,
                    IsPrimary = true,
                    StartDate = project.StartDate,
                    EndDate = project.EndDate,
                    Description = "由專案主檔核心人員同步。",
                    SortOrder = sortOrder,
                    IsActive = true,
                    CreatedById = currentEmployeeId,
                    CreatedAt = now
                };

                _db.ProjectMembers.Add(targetMember);
                projectMembers.Add(targetMember);
            }

            var targetAssignment = targetMember.ProjectMemberRoles
                .FirstOrDefault(x => x.MemberRoleId == memberRoleId && x.DeletedAt == null);

            if (targetAssignment == null)
            {
                targetAssignment = new ProjectMemberRole
                {
                    MemberRoleId = memberRoleId,
                    IsPrimary = true,
                    IsActive = true,
                    CreatedById = currentEmployeeId,
                    CreatedAt = now
                };
                targetMember.ProjectMemberRoles.Add(targetAssignment);
            }
            else
            {
                targetAssignment.IsPrimary = true;
                targetAssignment.IsActive = true;
                targetAssignment.UpdatedById = currentEmployeeId;
                targetAssignment.UpdatedAt = now;
            }

            targetMember.IsActive = true;
            targetMember.StartDate = project.StartDate ?? targetMember.StartDate;
            targetMember.EndDate = project.EndDate ?? targetMember.EndDate;
            targetMember.SortOrder = Math.Min(targetMember.SortOrder <= 0 ? sortOrder : targetMember.SortOrder, sortOrder);
            targetMember.UpdatedById = currentEmployeeId;
            targetMember.UpdatedAt = now;

            var affectedMembers = new HashSet<ProjectMember> { targetMember };
            foreach (var assignment in roleAssignments.Where(x => x.IsPrimary && x.ProjectMemberId != targetMember.Id))
            {
                SoftDeleteProjectMemberRole(assignment, currentEmployeeId, now);
                affectedMembers.Add(assignment.ProjectMember);
            }

            foreach (var member in affectedMembers)
            {
                RefreshLegacyProjectMemberMirrorOrDelete(member, currentEmployeeId, now);
            }
        }

        private static void SoftDeleteProjectMemberRole(ProjectMemberRole assignment, long? currentEmployeeId, DateTime now)
        {
            assignment.IsPrimary = false;
            assignment.IsActive = false;
            assignment.UpdatedById = currentEmployeeId;
            assignment.UpdatedAt = now;
            assignment.DeletedById = currentEmployeeId;
            assignment.DeletedAt = now;
        }

        private static void RefreshLegacyProjectMemberMirrorOrDelete(ProjectMember member, long? currentEmployeeId, DateTime now)
        {
            var remainingRole = member.ProjectMemberRoles
                .Where(x => x.DeletedAt == null)
                .OrderByDescending(x => x.IsPrimary)
                .ThenBy(x => x.MemberRoleId)
                .FirstOrDefault();

            if (remainingRole == null)
            {
                member.IsPrimary = false;
                member.IsActive = false;
                member.UpdatedById = currentEmployeeId;
                member.UpdatedAt = now;
                member.DeletedById = currentEmployeeId;
                member.DeletedAt = now;
                return;
            }

            member.MemberRoleId = remainingRole.MemberRoleId;
            member.IsPrimary = remainingRole.IsPrimary;
            member.IsActive = member.ProjectMemberRoles.Any(x => x.DeletedAt == null && x.IsActive);
            member.UpdatedById = currentEmployeeId;
            member.UpdatedAt = now;
        }

        private static IReadOnlyList<CoreProjectMemberAssignment> BuildCoreProjectMemberAssignments(ProjectEntity project)
        {
            return new[]
            {
                new CoreProjectMemberAssignment(CoreProjectMemberRole.ProjectManager, ToEmployeeId(project.ProjectManagerID), 10),
                new CoreProjectMemberAssignment(CoreProjectMemberRole.SiteManager, ToEmployeeId(project.SiteManagerID), 20),
                new CoreProjectMemberAssignment(CoreProjectMemberRole.Assistant, ToEmployeeId(project.ProjectAssistantID), 30),
                new CoreProjectMemberAssignment(CoreProjectMemberRole.Engineer, ToEmployeeId(project.ProjectEngineerID), 40)
            };
        }

        private static int? ToEmployeeId(long? value)
        {
            if (!value.HasValue || value.Value <= 0)
            {
                return null;
            }

            if (value.Value > int.MaxValue)
            {
                throw new InvalidOperationException("專案核心人員 ID 超過員工主檔可支援的範圍。");
            }

            return (int)value.Value;
        }

        private static class CoreProjectMemberRole
        {
            public const string ProjectManager = "PM";
            public const string SiteManager = "SITE_MANAGER";
            public const string Assistant = "ASSISTANT";
            public const string Engineer = "ENGINEER";
        }

        private sealed record CoreProjectMemberAssignment(string RoleCode, int? EmployeeId, int SortOrder);

        private static string ResolveProjectYearForDisplay(string? projectNo, string? fallbackYear)
        {
            return ProjectNoYearResolver.TryResolveYear(projectNo, out var resolvedYear)
                ? resolvedYear
                : (fallbackYear ?? string.Empty).Trim();
        }

        private static void Normalize(ProjectEditDto input)
        {
            input.ProjectNo = input.ProjectNo?.Trim().ToUpperInvariant();
            input.ProjectNameCN = input.ProjectNameCN?.Trim();
            input.ProjectNameEN = input.ProjectNameEN?.Trim();
            input.ProjectDescription = input.ProjectDescription?.Trim();
            input.ProjectStageCode = string.IsNullOrWhiteSpace(input.ProjectStageCode) ? "EXECUTING" : input.ProjectStageCode.Trim().ToUpperInvariant();
            input.BidNo = input.BidNo?.Trim();
            input.BidName = input.BidName?.Trim();
            input.TenderAgency = input.TenderAgency?.Trim();
            input.BidResultCode = string.IsNullOrWhiteSpace(input.BidResultCode) ? null : input.BidResultCode.Trim().ToUpperInvariant();
            input.LostReason = input.LostReason?.Trim();
            input.DepartmentID = input.DepartmentID?.Trim();
            input.Capacity = input.Capacity?.Trim();
            input.CapacityUnit = input.CapacityUnit?.Trim();
            input.City = input.City?.Trim();
            input.District = input.District?.Trim();
            input.Country = input.Country?.Trim();
            input.Address = input.Address?.Trim();
            input.ProjectItemSummary = input.ProjectItemSummary?.Trim();
            input.IssueSummary = input.IssueSummary?.Trim();
            input.Year = ProjectNoYearResolver.TryResolveYear(input.ProjectNo, out var resolvedYear)
                ? resolvedYear
                : input.Year?.Trim();
        }

        private static void ValidateBusinessRules(ProjectEditDto input)
        {
            if (string.IsNullOrWhiteSpace(input.ProjectNameCN))
            {
                throw new InvalidOperationException("專案名稱不可為空白。");
            }

            var normalizedStageCode = NormalizeStageCode(input.ProjectStageCode);
            var isBidProject = normalizedStageCode is "BIDDING" or "SUBMITTED" or "AWARDED" or "LOST" or "CANCELLED" or "CONVERTED";
            if (isBidProject && string.IsNullOrWhiteSpace(input.BidName))
            {
                throw new InvalidOperationException("標案名稱不可為空白。");
            }

            if (isBidProject && !string.IsNullOrWhiteSpace(input.ProjectNo) && !System.Text.RegularExpressions.Regex.IsMatch(input.ProjectNo.Trim(), @"^\d{2}B\d{3}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                throw new InvalidOperationException("備標專案編號格式必須為 YYBSSS，例如 26B001。");
            }

            if (!isBidProject && !input.ProjectStatusID.HasValue)
            {
                throw new InvalidOperationException("請選擇專案狀態。");
            }

            DateRangeValidator.ThrowIfInvalid(input.BidDate, input.BidDueDate, "投標日期", "投標截止日");
            DateRangeValidator.ThrowIfInvalid(input.BidDate, input.BidOpeningDate, "投標日期", "開標日期");
            DateRangeValidator.ThrowIfInvalid(input.StartDate, input.EndDate, "實際開工日", "預計完工日");
            DateRangeValidator.ThrowIfInvalid(input.StartDate, input.ActualCompletionDate, "實際開工日", "實際完工日");
            DateRangeValidator.ThrowIfInvalid(input.ContractStartDate, input.ContractEndDate, "合約起始日", "合約完成日");
            DateRangeValidator.ThrowIfInvalid(input.WarrantyStartDate, input.WarrantyEndDate, "保固起始日", "保固完成日");

            if (input.AcceptanceDate.HasValue && input.ActualCompletionDate.HasValue && input.AcceptanceDate.Value.Date < input.ActualCompletionDate.Value.Date)
            {
                throw new InvalidOperationException("驗收日不可早於實際完工日。");
            }

            if (input.CloseDate.HasValue && input.AcceptanceDate.HasValue && input.CloseDate.Value.Date < input.AcceptanceDate.Value.Date)
            {
                throw new InvalidOperationException("結案日不可早於驗收日。");
            }
        }

        private static string BuildFormalProjectNoFromBid(string bidProjectNo)
        {
            var normalized = RequireProjectNo(bidProjectNo);
            if (!System.Text.RegularExpressions.Regex.IsMatch(normalized, @"^\d{2}B\d{3}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                throw new InvalidOperationException($"備標專案編號 {normalized} 不符合 YYBSSS 格式，無法轉正式專案。");
            }

            return normalized.Substring(0, 2) + "D" + normalized.Substring(3, 3);
        }

        private static string RequireProjectNo(string? projectNo)
        {
            if (string.IsNullOrWhiteSpace(projectNo))
            {
                throw new InvalidOperationException("請輸入專案編號。");
            }

            var normalizedProjectNo = projectNo.Trim().ToUpperInvariant();
            if (normalizedProjectNo.Length != 6 || !normalizedProjectNo.All(char.IsLetterOrDigit))
            {
                throw new InvalidOperationException("專案編號只可輸入 6 碼英數字。");
            }

            if (!char.IsDigit(normalizedProjectNo[0]) || !char.IsDigit(normalizedProjectNo[1]))
            {
                throw new InvalidOperationException("專案編號前兩碼必須為西元年度後兩碼，例如 26D001 會推算為 2026。");
            }

            return normalizedProjectNo;
        }

        private async Task ValidateLookupReferencesAsync(ProjectEditDto input, CancellationToken cancellationToken)
        {
            await EnsureCodeCodeAsync(input.ProjectStageCode, "PROJECT_STAGE", "案件階段", cancellationToken, required: true);
            await EnsureCodeCodeAsync(input.BidResultCode, "PROJECT_BID_RESULT", "投標結果", cancellationToken);

            var normalizedStageCode = NormalizeStageCode(input.ProjectStageCode);
            var isBidProject = normalizedStageCode is "BIDDING" or "SUBMITTED" or "AWARDED" or "LOST" or "CANCELLED" or "CONVERTED";
            if (!isBidProject)
            {
                await EnsureCodeTypeAsync(input.ProjectStatusID, "PROJECT_STATUS", "專案狀態", cancellationToken, required: true);
            }

            await EnsureCodeTypeAsync(input.ProjectTypeID, "PROJECT_TYPE", "專案類型", cancellationToken);
            await EnsureCodeTypeAsync(input.RecognitionMethodID, "RECOGNITION_METHOD", "認列方式", cancellationToken);
            await EnsureCurrencyAsync(input.OriginalCurrencyID, "原幣別", cancellationToken);
        }

        private async Task EnsureCodeCodeAsync(string? code, string codeType, string fieldName, CancellationToken cancellationToken, bool required = false)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                if (required)
                {
                    throw new InvalidOperationException($"請選擇{fieldName}。");
                }
                return;
            }

            var normalizedCode = code.Trim().ToUpperInvariant();
            var exists = await _db.CommonCodes.AsNoTracking().AnyAsync(
                x => x.CodeType == codeType && x.Code == normalizedCode && x.IsActive,
                cancellationToken);

            if (!exists)
            {
                throw new InvalidOperationException($"{fieldName}代碼不存在或已停用。");
            }
        }

        private static string GetProjectStageName(string? code)
        {
            return (code ?? string.Empty).Trim().ToUpperInvariant() switch
            {
                "BIDDING" => "備標中",
                "SUBMITTED" => "已投標",
                "AWARDED" => "已得標",
                "LOST" => "未得標",
                "CANCELLED" => "取消備標",
                "CONVERTED" => "已轉正式",
                "CONTRACTED" => "已簽約",
                "EXECUTING" => "執行中",
                "CLOSED" => "已結案",
                _ => "執行中"
            };
        }

        private async Task EnsureCodeTypeAsync(int? id, string codeType, string fieldName, CancellationToken cancellationToken, bool required = false)
        {
            if (!id.HasValue)
            {
                if (required)
                {
                    throw new InvalidOperationException($"請選擇{fieldName}。");
                }
                return;
            }

            var exists = await _db.CommonCodes.AsNoTracking().AnyAsync(
                x => x.Id == id.Value && x.CodeType == codeType && x.IsActive,
                cancellationToken);

            if (!exists)
            {
                throw new InvalidOperationException($"{fieldName}代碼不存在或已停用。");
            }
        }

        private async Task EnsureCurrencyAsync(int? id, string fieldName, CancellationToken cancellationToken, bool required = false)
        {
            if (!id.HasValue)
            {
                if (required)
                {
                    throw new InvalidOperationException($"請選擇{fieldName}。");
                }
                return;
            }

            var exists = await _db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == id.Value && x.IsActive,
                cancellationToken);

            if (!exists)
            {
                throw new InvalidOperationException($"{fieldName}不存在或已停用。");
            }
        }

        private static bool IsBidStageCode(string? stageCode)
        {
            var normalized = NormalizeStageCode(stageCode);
            return normalized is "BIDDING" or "SUBMITTED" or "AWARDED" or "LOST" or "CANCELLED" or "CONVERTED";
        }

        private async Task EnsureBidSequenceAvailableAsync(string bidProjectNo, int? currentId, CancellationToken cancellationToken)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(bidProjectNo, @"^\d{2}B\d{3}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                return;
            }

            var formalProjectNo = BuildFormalProjectNoFromBid(bidProjectNo);
            var formalExists = await _db.Projects.AsNoTracking().AnyAsync(
                x => x.ProjectNo == formalProjectNo && (!currentId.HasValue || x.Id != currentId.Value),
                cancellationToken);

            if (formalExists)
            {
                throw new InvalidOperationException($"流水號已被正式專案 {formalProjectNo} 使用，請重新取號。");
            }
        }

        private void AddProjectStatusLog(int projectId, string oldStatus, string newStatus, string action, string stepName, long? employeeId, string? remark)
        {
            var changedByName = employeeId.HasValue
                ? _db.Employees.AsNoTracking()
                    .Where(x => x.Id == employeeId.Value)
                    .Select(x => x.DisplayName)
                    .FirstOrDefault()
                : null;

            _db.StatusLogs.Add(new StatusLog
            {
                DocType = "PROJECT",
                DocId = projectId,
                OldStatus = oldStatus ?? string.Empty,
                NewStatus = newStatus ?? string.Empty,
                Action = action,
                StepName = stepName,
                ChangedById = employeeId?.ToString(),
                ChangedByName = changedByName,
                ChangedAt = DateTime.UtcNow,
                Remark = remark
            });
        }

        private async Task EnsureProjectNoUniqueAsync(string projectNo, int? currentId, CancellationToken cancellationToken)
        {
            var exists = await _db.Projects.AnyAsync(x => x.ProjectNo == projectNo && (!currentId.HasValue || x.Id != currentId.Value), cancellationToken);
            if (exists)
            {
                throw new InvalidOperationException($"專案編號 {projectNo} 已存在。");
            }
        }

    }
}
