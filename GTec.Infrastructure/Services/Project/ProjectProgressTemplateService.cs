using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectProgressTemplateService : IProjectProgressTemplateService
    {
        private const string ProgressTypeCodeType = "PROJECT_PROGRESS_TYPE";
        private const string DefaultProgressStatusCode = "NOT_STARTED";
        private readonly ApplicationDbContext _db;
        private readonly IProjectAmountSummaryService _amountSummaryService;

        public ProjectProgressTemplateService(ApplicationDbContext db, IProjectAmountSummaryService amountSummaryService)
        {
            _db = db;
            _amountSummaryService = amountSummaryService;
        }

        public async Task<ProjectDto?> GetProjectAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var project = await (
                from p in _db.Projects.AsNoTracking()
                join projectType in _db.CommonCodes.AsNoTracking() on p.ProjectTypeID equals projectType.Id into projectTypeJoin
                from projectType in projectTypeJoin.DefaultIfEmpty()
                join projectStatus in _db.CommonCodes.AsNoTracking() on p.ProjectStatusID equals projectStatus.Id into projectStatusJoin
                from projectStatus in projectStatusJoin.DefaultIfEmpty()
                join projectStage in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == "PROJECT_STAGE") on p.ProjectStageCode equals projectStage.Code into projectStageJoin
                from projectStage in projectStageJoin.DefaultIfEmpty()
                join manager in _db.Employees.AsNoTracking() on p.ProjectManagerID equals (long?)manager.Id into managerJoin
                from manager in managerJoin.DefaultIfEmpty()
                where p.Id == projectId
                select new ProjectDto
                {
                    Id = p.Id,
                    ProjectNo = p.ProjectNo,
                    ProjectNameCN = p.ProjectNameCN,
                    ProjectNameEN = p.ProjectNameEN,
                    ProjectDescription = p.ProjectDescription,
                    CoverProjectPhotoId = p.CoverProjectPhotoId,
                    ProjectStageCode = p.ProjectStageCode,
                    ProjectStageName = projectStage != null ? projectStage.Name : p.ProjectStageCode,
                    BidNo = p.BidNo,
                    TenderAgency = p.TenderAgency,
                    BidDate = p.BidDate,
                    BidDueDate = p.BidDueDate,
                    BidOpeningDate = p.BidOpeningDate,
                    BidAmount = p.BidAmount,
                    BidResultCode = p.BidResultCode,
                    AwardDate = p.AwardDate,
                    LostReason = p.LostReason,
                    OwnerID = p.OwnerID,
                    OrdererID = p.OrdererID,
                    ProjectManagerID = p.ProjectManagerID,
                    ProjectManagerName = manager != null ? manager.DisplayName : null,
                    SiteManagerID = p.SiteManagerID,
                    ProjectAssistantID = p.ProjectAssistantID,
                    ProjectEngineerID = p.ProjectEngineerID,
                    DepartmentID = p.DepartmentID,
                    ProjectTypeID = p.ProjectTypeID,
                    ProjectTypeName = projectType != null ? projectType.Name : null,
                    ProjectStatusID = p.ProjectStatusID,
                    ProjectStatusName = projectStatus != null ? projectStatus.Name : null,
                    City = p.City,
                    Address = p.Address,
                    Year = p.Year,
                    IsActive = p.IsActive,
                    StartDate = p.StartDate,
                    EndDate = p.EndDate,
                    ContractAmountLocal = null,
                    ProgressPercent = p.ProgressPercent,
                    GrossMarginRate = p.GrossMarginRate,
                    ProjectItemSummary = p.ProjectItemSummary,
                    IssueSummary = p.IssueSummary,
                    CreatedBy = p.CreatedBy,
                    CreatedDate = p.CreatedDate,
                    LastModifiedBy = p.LastModifiedBy,
                    LastModifiedDate = p.LastModifiedDate
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (project != null)
            {
                var amountSummary = await _amountSummaryService.GetSummaryAsync(project.Id, cancellationToken);
                ApplyProjectAmountSummary(project, amountSummary);
            }

            return project;
        }

        private static void ApplyProjectAmountSummary(ProjectDto dto, ProjectAmountSummaryDto summary)
        {
            dto.BudgetAmount = summary.BudgetAmount;
            dto.BudgetAmountSummary = summary.BudgetAmount;
            dto.ContractAmountOrig = summary.RevenueOriginalContractAmount;
            dto.ContractAmountLocal = summary.RevenueContractAmount;
            dto.OriginalContractAmountSummary = summary.RevenueOriginalContractAmount;
            dto.CurrentContractAmountSummary = summary.RevenueContractAmount;
            dto.EffectiveContractCount = summary.EffectiveContractCount;
            dto.CurrentBudgetItemCount = summary.CurrentBudgetItemCount;
            dto.CurrentBudgetReference = summary.CurrentBudgetReference;
            dto.GrossMarginRate = summary.BudgetGrossMarginRate;
        }

        public async Task<IReadOnlyList<ProjectProgressTemplateListItemDto>> GetListAsync(CancellationToken cancellationToken = default)
        {
            var templates = await _db.ProjectProgressTemplates
                .AsNoTracking()
                .Where(x => x.DeletedAt == null)
                .OrderByDescending(x => x.IsDefault)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.TemplateName)
                .Select(x => new ProjectProgressTemplateListItemDto
                {
                    Id = x.Id,
                    TemplateCode = x.TemplateCode,
                    TemplateName = x.TemplateName,
                    Description = x.Description,
                    IsDefault = x.IsDefault,
                    IsActive = x.IsActive,
                    SortOrder = x.SortOrder,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync(cancellationToken);

            var templateIds = templates.Select(x => x.Id).ToList();
            if (!templateIds.Any())
            {
                return templates;
            }

            var itemStats = await _db.ProjectProgressTemplateItems
                .AsNoTracking()
                .Where(x => templateIds.Contains(x.TemplateId) && x.DeletedAt == null && x.IsActive)
                .GroupBy(x => x.TemplateId)
                .Select(x => new
                {
                    TemplateId = x.Key,
                    Count = x.Count(),
                    TotalWeightPercent = x.Sum(y => y.WeightPercent)
                })
                .ToListAsync(cancellationToken);

            foreach (var template in templates)
            {
                var stat = itemStats.FirstOrDefault(x => x.TemplateId == template.Id);
                if (stat != null)
                {
                    template.ActiveItemCount = stat.Count;
                    template.TotalWeightPercent = stat.TotalWeightPercent;
                }
            }

            return templates;
        }

        public async Task<ProjectProgressTemplateEditDto> GetTemplateForCreateAsync(CancellationToken cancellationToken = default)
        {
            var nextSortOrder = await _db.ProjectProgressTemplates
                .AsNoTracking()
                .Where(x => x.DeletedAt == null)
                .Select(x => (int?)x.SortOrder)
                .MaxAsync(cancellationToken) ?? 0;

            return new ProjectProgressTemplateEditDto
            {
                SortOrder = nextSortOrder + 10,
                IsActive = true
            };
        }

        public async Task<ProjectProgressTemplateEditDto> GetTemplateForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var template = await _db.ProjectProgressTemplates
                .AsNoTracking()
                .Where(x => x.Id == id && x.DeletedAt == null)
                .Select(x => new ProjectProgressTemplateEditDto
                {
                    Id = x.Id,
                    TemplateCode = x.TemplateCode,
                    TemplateName = x.TemplateName,
                    Description = x.Description,
                    IsDefault = x.IsDefault,
                    IsActive = x.IsActive,
                    SortOrder = x.SortOrder
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (template == null)
            {
                throw new KeyNotFoundException("找不到指定的專案進度範本。");
            }

            return template;
        }

        public async Task<int> CreateTemplateAsync(ProjectProgressTemplateEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            ValidateTemplate(input);
            await EnsureTemplateCodeUniqueAsync(null, input.TemplateCode, cancellationToken);

            var now = DateTime.UtcNow;
            if (input.IsDefault)
            {
                await ClearDefaultTemplatesAsync(null, currentEmployeeId, now, cancellationToken);
            }

            var template = new ProjectProgressTemplate
            {
                TemplateCode = input.TemplateCode.Trim().ToUpperInvariant(),
                TemplateName = input.TemplateName.Trim(),
                Description = input.Description?.Trim(),
                IsDefault = input.IsDefault,
                IsActive = input.IsActive,
                SortOrder = input.SortOrder,
                CreatedById = currentEmployeeId,
                CreatedAt = now
            };

            _db.ProjectProgressTemplates.Add(template);
            await _db.SaveChangesAsync(cancellationToken);
            return template.Id;
        }

        public async Task UpdateTemplateAsync(ProjectProgressTemplateEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            if (!input.Id.HasValue || input.Id.Value <= 0)
            {
                throw new InvalidOperationException("缺少專案進度範本識別碼。");
            }

            ValidateTemplate(input);
            await EnsureTemplateCodeUniqueAsync(input.Id.Value, input.TemplateCode, cancellationToken);

            var template = await _db.ProjectProgressTemplates
                .FirstOrDefaultAsync(x => x.Id == input.Id.Value && x.DeletedAt == null, cancellationToken);

            if (template == null)
            {
                throw new KeyNotFoundException("找不到指定的專案進度範本。");
            }

            var now = DateTime.UtcNow;
            if (input.IsDefault)
            {
                await ClearDefaultTemplatesAsync(input.Id.Value, currentEmployeeId, now, cancellationToken);
            }

            template.TemplateCode = input.TemplateCode.Trim().ToUpperInvariant();
            template.TemplateName = input.TemplateName.Trim();
            template.Description = input.Description?.Trim();
            template.IsDefault = input.IsDefault;
            template.IsActive = input.IsActive;
            template.SortOrder = input.SortOrder;
            template.UpdatedById = currentEmployeeId;
            template.UpdatedAt = now;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteTemplateAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var template = await _db.ProjectProgressTemplates
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);

            if (template == null)
            {
                throw new KeyNotFoundException("找不到指定的專案進度範本。");
            }

            var now = DateTime.UtcNow;
            template.IsActive = false;
            template.IsDefault = false;
            template.DeletedById = currentEmployeeId;
            template.DeletedAt = now;

            var items = await _db.ProjectProgressTemplateItems
                .Where(x => x.TemplateId == id && x.DeletedAt == null)
                .ToListAsync(cancellationToken);

            foreach (var item in items)
            {
                item.IsActive = false;
                item.DeletedById = currentEmployeeId;
                item.DeletedAt = now;
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ProjectProgressTemplateItemListItemDto>> GetItemsAsync(int templateId, CancellationToken cancellationToken = default)
        {
            await EnsureTemplateExistsAsync(templateId, cancellationToken);

            return await (
                from item in _db.ProjectProgressTemplateItems.AsNoTracking()
                join type in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == ProgressTypeCodeType) on item.ProgressTypeCode equals type.Code
                where item.TemplateId == templateId && item.DeletedAt == null
                orderby item.SortOrder, item.Id
                select new ProjectProgressTemplateItemListItemDto
                {
                    Id = item.Id,
                    TemplateId = item.TemplateId,
                    ProgressTypeCode = type.Code,
                    ProgressTypeName = type.Name,
                    Title = item.Title,
                    Description = item.Description,
                    WeightPercent = item.WeightPercent,
                    SortOrder = item.SortOrder,
                    IsActive = item.IsActive
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<ProjectProgressTemplateItemEditDto> GetItemForCreateAsync(int templateId, CancellationToken cancellationToken = default)
        {
            await EnsureTemplateExistsAsync(templateId, cancellationToken);

            var nextSortOrder = await _db.ProjectProgressTemplateItems
                .AsNoTracking()
                .Where(x => x.TemplateId == templateId && x.DeletedAt == null)
                .Select(x => (int?)x.SortOrder)
                .MaxAsync(cancellationToken) ?? 0;

            return new ProjectProgressTemplateItemEditDto
            {
                TemplateId = templateId,
                SortOrder = nextSortOrder + 10,
                IsActive = true
            };
        }

        public async Task<ProjectProgressTemplateItemEditDto> GetItemForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var item = await _db.ProjectProgressTemplateItems
                .AsNoTracking()
                .Where(x => x.Id == id && x.DeletedAt == null)
                .Select(x => new ProjectProgressTemplateItemEditDto
                {
                    Id = x.Id,
                    TemplateId = x.TemplateId,
                    ProgressTypeCode = x.ProgressTypeCode,
                    Title = x.Title,
                    Description = x.Description,
                    WeightPercent = x.WeightPercent,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (item == null)
            {
                throw new KeyNotFoundException("找不到指定的進度範本項目。");
            }

            return item;
        }

        public async Task<int> CreateItemAsync(ProjectProgressTemplateItemEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            ValidateItem(input);
            await EnsureTemplateExistsAsync(input.TemplateId, cancellationToken);
            await EnsureProgressTypeExistsAsync(input.ProgressTypeCode, cancellationToken);
            await EnsureTemplateItemWeightLimitAsync(null, input.TemplateId, input.WeightPercent, input.IsActive, cancellationToken);

            var now = DateTime.UtcNow;
            var item = new ProjectProgressTemplateItem
            {
                TemplateId = input.TemplateId,
                ProgressTypeCode = input.ProgressTypeCode!.Trim(),
                Title = input.Title.Trim(),
                Description = input.Description?.Trim(),
                WeightPercent = input.WeightPercent,
                SortOrder = input.SortOrder,
                IsActive = input.IsActive,
                CreatedById = currentEmployeeId,
                CreatedAt = now
            };

            _db.ProjectProgressTemplateItems.Add(item);
            await _db.SaveChangesAsync(cancellationToken);
            return item.Id;
        }

        public async Task UpdateItemAsync(ProjectProgressTemplateItemEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            if (!input.Id.HasValue || input.Id.Value <= 0)
            {
                throw new InvalidOperationException("缺少進度範本項目識別碼。");
            }

            ValidateItem(input);
            await EnsureTemplateExistsAsync(input.TemplateId, cancellationToken);
            await EnsureProgressTypeExistsAsync(input.ProgressTypeCode, cancellationToken);
            await EnsureTemplateItemWeightLimitAsync(input.Id.Value, input.TemplateId, input.WeightPercent, input.IsActive, cancellationToken);

            var item = await _db.ProjectProgressTemplateItems
                .FirstOrDefaultAsync(x => x.Id == input.Id.Value && x.DeletedAt == null, cancellationToken);

            if (item == null)
            {
                throw new KeyNotFoundException("找不到指定的進度範本項目。");
            }

            var now = DateTime.UtcNow;
            item.TemplateId = input.TemplateId;
            item.ProgressTypeCode = input.ProgressTypeCode!.Trim();
            item.Title = input.Title.Trim();
            item.Description = input.Description?.Trim();
            item.WeightPercent = input.WeightPercent;
            item.SortOrder = input.SortOrder;
            item.IsActive = input.IsActive;
            item.UpdatedById = currentEmployeeId;
            item.UpdatedAt = now;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteItemAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var item = await _db.ProjectProgressTemplateItems
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);

            if (item == null)
            {
                throw new KeyNotFoundException("找不到指定的進度範本項目。");
            }

            var now = DateTime.UtcNow;
            item.IsActive = false;
            item.DeletedById = currentEmployeeId;
            item.DeletedAt = now;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetActiveTemplateOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.ProjectProgressTemplates
                .AsNoTracking()
                .Where(x => x.DeletedAt == null && x.IsActive)
                .OrderByDescending(x => x.IsDefault)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.TemplateName)
                .Select(x => new LookupOptionDto
                {
                    Id = x.Id,
                    Code = x.TemplateCode,
                    Name = x.TemplateName
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetProgressTypeOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await GetCodeOptionsAsync(ProgressTypeCodeType, cancellationToken);
        }

        public async Task ApplyTemplateToProjectAsync(ProjectProgressTemplateApplyDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            if (input.ProjectId <= 0)
            {
                throw new InvalidOperationException("缺少專案資料。");
            }

            if (input.TemplateId <= 0)
            {
                throw new InvalidOperationException("請選擇進度範本。");
            }

            var project = await _db.Projects
                .FirstOrDefaultAsync(x => x.Id == input.ProjectId, cancellationToken);

            if (project == null)
            {
                throw new KeyNotFoundException("找不到指定的專案資料。");
            }

            var template = await _db.ProjectProgressTemplates
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == input.TemplateId && x.DeletedAt == null && x.IsActive, cancellationToken);

            if (template == null)
            {
                throw new KeyNotFoundException("找不到可套用的專案進度範本。");
            }

            var projectHasProgress = await _db.ProjectProgresses
                .AsNoTracking()
                .AnyAsync(x => x.ProjectId == input.ProjectId && x.DeletedAt == null, cancellationToken);

            if (projectHasProgress)
            {
                throw new InvalidOperationException("此專案已經有進度項目，為避免重複建立，請先確認既有資料後再套用範本。");
            }

            var items = await _db.ProjectProgressTemplateItems
                .AsNoTracking()
                .Where(x => x.TemplateId == input.TemplateId && x.DeletedAt == null && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);

            if (!items.Any())
            {
                throw new InvalidOperationException("此範本尚未建立有效進度項目，無法套用。");
            }

            var totalWeight = items.Sum(x => x.WeightPercent);
            if (totalWeight > 100m)
            {
                throw new InvalidOperationException($"此範本的有效項目權重合計為 {totalWeight:0.##}%，不可超過 100%。");
            }

            var now = DateTime.UtcNow;
            var createdProgressItems = new List<ProjectProgress>();
            foreach (var item in items)
            {
                var progress = new ProjectProgress
                {
                    ProjectId = input.ProjectId,
                    ProgressTypeCode = item.ProgressTypeCode,
                    Title = item.Title,
                    Description = item.Description,
                    ProgressStatusCode = DefaultProgressStatusCode,
                    WeightPercent = item.WeightPercent,
                    ProgressPercent = 0m,
                    SortOrder = item.SortOrder,
                    IsActive = true,
                    CreatedById = currentEmployeeId,
                    CreatedAt = now
                };

                createdProgressItems.Add(progress);
                _db.ProjectProgresses.Add(progress);
            }

            project.ProgressPercent = 0m;
            project.LastModifiedBy = currentEmployeeId;
            project.LastModifiedDate = now;

            await _db.SaveChangesAsync(cancellationToken);

            foreach (var progress in createdProgressItems)
            {
                _db.ProjectProgressLogs.Add(new ProjectProgressLog
                {
                    ProjectProgressId = progress.Id,
                    ProjectId = progress.ProjectId,
                    ChangeType = "CREATE",
                    NewProgressPercent = progress.ProgressPercent,
                    NewProgressStatusCode = progress.ProgressStatusCode,
                    NewWeightPercent = progress.WeightPercent,
                    NewResponsibleEmployeeId = progress.ResponsibleEmployeeId,
                    NewActualStartDate = progress.ActualStartDate,
                    NewActualEndDate = progress.ActualEndDate,
                    NewIsActive = progress.IsActive,
                    ChangeNote = $"套用進度範本：{template.TemplateName}",
                    ChangedById = currentEmployeeId,
                    ChangedAt = now
                });
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        private async Task<IReadOnlyList<LookupOptionDto>> GetCodeOptionsAsync(string codeType, CancellationToken cancellationToken)
        {
            return await _db.CommonCodes
                .AsNoTracking()
                .Where(x => x.CodeType == codeType && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .Select(x => new LookupOptionDto
                {
                    Id = x.Id,
                    Code = x.Code,
                    Name = x.Name
                })
                .ToListAsync(cancellationToken);
        }

        private async Task EnsureTemplateExistsAsync(int templateId, CancellationToken cancellationToken)
        {
            var exists = await _db.ProjectProgressTemplates
                .AsNoTracking()
                .AnyAsync(x => x.Id == templateId && x.DeletedAt == null, cancellationToken);

            if (!exists)
            {
                throw new KeyNotFoundException("找不到指定的專案進度範本。");
            }
        }

        private async Task EnsureTemplateCodeUniqueAsync(int? id, string templateCode, CancellationToken cancellationToken)
        {
            var code = templateCode.Trim().ToUpperInvariant();
            var exists = await _db.ProjectProgressTemplates
                .AsNoTracking()
                .AnyAsync(x => x.DeletedAt == null && x.TemplateCode == code && (!id.HasValue || x.Id != id.Value), cancellationToken);

            if (exists)
            {
                throw new InvalidOperationException("範本代碼已存在，請改用其他代碼。");
            }
        }

        private async Task EnsureProgressTypeExistsAsync(string? progressTypeCode, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(progressTypeCode))
            {
                throw new InvalidOperationException("請選擇進度類型。");
            }

            var exists = await _db.CommonCodes
                .AsNoTracking()
                .AnyAsync(x => x.Code == progressTypeCode.Trim() && x.CodeType == ProgressTypeCodeType && x.IsActive, cancellationToken);

            if (!exists)
            {
                throw new InvalidOperationException("找不到指定的進度類型，請先建立 PROJECT_PROGRESS_TYPE 代碼。");
            }
        }

        private async Task EnsureTemplateItemWeightLimitAsync(int? id, int templateId, decimal weightPercent, bool isActive, CancellationToken cancellationToken)
        {
            if (!isActive)
            {
                return;
            }

            var currentWeight = await _db.ProjectProgressTemplateItems
                .AsNoTracking()
                .Where(x => x.TemplateId == templateId && x.DeletedAt == null && x.IsActive && (!id.HasValue || x.Id != id.Value))
                .SumAsync(x => x.WeightPercent, cancellationToken);

            if (currentWeight + weightPercent > 100m)
            {
                throw new InvalidOperationException($"同一範本的有效項目權重總和不可超過 100%。目前其他項目權重合計為 {currentWeight:0.##}%。");
            }
        }

        private async Task ClearDefaultTemplatesAsync(int? exceptTemplateId, int? currentEmployeeId, DateTime now, CancellationToken cancellationToken)
        {
            var templates = await _db.ProjectProgressTemplates
                .Where(x => x.DeletedAt == null && x.IsDefault && (!exceptTemplateId.HasValue || x.Id != exceptTemplateId.Value))
                .ToListAsync(cancellationToken);

            foreach (var template in templates)
            {
                template.IsDefault = false;
                template.UpdatedById = currentEmployeeId;
                template.UpdatedAt = now;
            }
        }

        private static void ValidateTemplate(ProjectProgressTemplateEditDto input)
        {
            if (string.IsNullOrWhiteSpace(input.TemplateCode))
            {
                throw new InvalidOperationException("請輸入範本代碼。");
            }

            if (string.IsNullOrWhiteSpace(input.TemplateName))
            {
                throw new InvalidOperationException("請輸入範本名稱。");
            }

            if (input.SortOrder < 0)
            {
                throw new InvalidOperationException("排序不可小於 0。");
            }
        }

        private static void ValidateItem(ProjectProgressTemplateItemEditDto input)
        {
            if (input.TemplateId <= 0)
            {
                throw new InvalidOperationException("缺少範本資料。");
            }

            if (string.IsNullOrWhiteSpace(input.ProgressTypeCode))
            {
                throw new InvalidOperationException("請選擇進度類型。");
            }

            if (string.IsNullOrWhiteSpace(input.Title))
            {
                throw new InvalidOperationException("請輸入進度項目。");
            }

            if (input.WeightPercent < 0m || input.WeightPercent > 100m)
            {
                throw new InvalidOperationException("權重必須介於 0 到 100。");
            }

            if (input.SortOrder < 0)
            {
                throw new InvalidOperationException("排序不可小於 0。");
            }
        }
    }
}
