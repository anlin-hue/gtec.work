using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectProgressService : IProjectProgressService
    {
        private const string ProgressTypeCodeType = "PROJECT_PROGRESS_TYPE";
        private const string ProgressStatusCodeType = "PROJECT_PROGRESS_STATUS";
        private readonly ApplicationDbContext _db;
        private readonly IProjectAmountSummaryService _amountSummaryService;

        public ProjectProgressService(ApplicationDbContext db, IProjectAmountSummaryService amountSummaryService)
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

        public async Task<IReadOnlyList<ProjectProgressListItemDto>> GetListByProjectIdAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var today = DateTime.UtcNow.Date;

            return await (
                from progress in _db.ProjectProgresses.AsNoTracking()
                join type in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == ProgressTypeCodeType) on progress.ProgressTypeCode equals type.Code
                join status in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == ProgressStatusCodeType) on progress.ProgressStatusCode equals status.Code
                join employee in _db.Employees.AsNoTracking() on progress.ResponsibleEmployeeId equals employee.Id into employeeJoin
                from employee in employeeJoin.DefaultIfEmpty()
                join dept in _db.Departments.AsNoTracking() on employee.DepartmentId equals dept.DepartmentCode into deptJoin
                from dept in deptJoin.DefaultIfEmpty()
                where progress.ProjectId == projectId && progress.DeletedAt == null
                orderby progress.SortOrder, progress.PlannedEndDate, progress.Id
                select new ProjectProgressListItemDto
                {
                    Id = progress.Id,
                    ProjectId = progress.ProjectId,
                    ProgressTypeCode = type.Code,
                    ProgressTypeName = type.Name,
                    Title = progress.Title,
                    Description = progress.Description,
                    ResponsibleEmployeeId = progress.ResponsibleEmployeeId,
                    ResponsibleEmployeeNo = employee != null ? employee.EmployeeNo : null,
                    ResponsibleEmployeeName = employee != null ? employee.DisplayName : null,
                    ResponsibleDepartmentName = dept != null ? dept.DepartmentName : null,
                    ProgressStatusCode = status.Code,
                    ProgressStatusName = status.Name,
                    WeightPercent = progress.WeightPercent,
                    ProgressPercent = progress.ProgressPercent,
                    PlannedStartDate = progress.PlannedStartDate,
                    PlannedEndDate = progress.PlannedEndDate,
                    ActualStartDate = progress.ActualStartDate,
                    ActualEndDate = progress.ActualEndDate,
                    IsDelayed = progress.IsActive && progress.PlannedEndDate.HasValue && progress.PlannedEndDate.Value.Date < today && progress.ProgressPercent < 100m && progress.ProgressStatusCode != ProgressStatusCode.Cancelled,
                    SortOrder = progress.SortOrder,
                    IsActive = progress.IsActive
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<ProjectProgressSummaryDto> GetSummaryByProjectIdAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var items = await GetListByProjectIdAsync(projectId, cancellationToken);
            var activeItems = items.Where(x => x.IsActive).ToList();
            var effectiveItems = activeItems.Where(x => x.ProgressStatusCode != ProgressStatusCode.Cancelled).ToList();

            return new ProjectProgressSummaryDto
            {
                ProjectId = projectId,
                TotalItemCount = items.Count,
                ActiveItemCount = activeItems.Count,
                TotalWeightPercent = effectiveItems.Sum(x => x.WeightPercent),
                TotalProgressPercent = Math.Round(effectiveItems.Sum(x => x.WeightPercent * x.ProgressPercent / 100m), 2),
                NotStartedItemCount = activeItems.Count(x => x.ProgressStatusCode == ProgressStatusCode.NotStarted),
                InProgressItemCount = activeItems.Count(x => x.ProgressStatusCode == ProgressStatusCode.InProgress),
                DelayedItemCount = activeItems.Count(x => x.IsDelayed || x.ProgressStatusCode == ProgressStatusCode.Delayed),
                CompletedItemCount = activeItems.Count(x => x.ProgressStatusCode == ProgressStatusCode.Completed || x.ProgressPercent >= 100m),
                CancelledItemCount = activeItems.Count(x => x.ProgressStatusCode == ProgressStatusCode.Cancelled)
            };
        }


        public async Task<IReadOnlyList<ProjectProgressLogListItemDto>> GetLogsByProgressIdAsync(int progressId, CancellationToken cancellationToken = default)
        {
            return await GetProgressLogQuery()
                .Where(x => x.ProjectProgressId == progressId)
                .OrderByDescending(x => x.ChangedAt)
                .ThenByDescending(x => x.Id)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<ProjectProgressLogListItemDto>> GetRecentLogsByProjectIdAsync(int projectId, int take = 5, CancellationToken cancellationToken = default)
        {
            var safeTake = take <= 0 ? 5 : Math.Min(take, 20);

            return await GetProgressLogQuery()
                .Where(x => x.ProjectId == projectId)
                .OrderByDescending(x => x.ChangedAt)
                .ThenByDescending(x => x.Id)
                .Take(safeTake)
                .ToListAsync(cancellationToken);
        }

        public async Task<ProjectProgressEditDto> GetForCreateAsync(int projectId, CancellationToken cancellationToken = default)
        {
            await EnsureProjectExistsAsync(projectId, cancellationToken);

            var nextSortOrder = await _db.ProjectProgresses
                .AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.DeletedAt == null)
                .Select(x => (int?)x.SortOrder)
                .MaxAsync(cancellationToken) ?? 0;

            return new ProjectProgressEditDto
            {
                ProjectId = projectId,
                ProgressStatusCode = ProgressStatusCode.NotStarted,
                SortOrder = nextSortOrder + 10,
                IsActive = true
            };
        }

        public async Task<ProjectProgressEditDto> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var progress = await _db.ProjectProgresses
                .AsNoTracking()
                .Where(x => x.Id == id && x.DeletedAt == null)
                .Select(x => new ProjectProgressEditDto
                {
                    Id = x.Id,
                    ProjectId = x.ProjectId,
                    ProgressTypeCode = x.ProgressTypeCode,
                    Title = x.Title,
                    ResponsibleEmployeeId = x.ResponsibleEmployeeId,
                    ProgressStatusCode = x.ProgressStatusCode,
                    WeightPercent = x.WeightPercent,
                    ProgressPercent = x.ProgressPercent,
                    PlannedStartDate = x.PlannedStartDate,
                    PlannedEndDate = x.PlannedEndDate,
                    ActualStartDate = x.ActualStartDate,
                    ActualEndDate = x.ActualEndDate,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (progress == null)
            {
                throw new KeyNotFoundException("找不到指定的專案進度資料。");
            }

            return progress;
        }

        public async Task<int> CreateAsync(ProjectProgressEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            Validate(input);
            await EnsureProjectExistsAsync(input.ProjectId, cancellationToken);
            await EnsureProgressTypeExistsAsync(input.ProgressTypeCode, cancellationToken);
            await EnsureProgressStatusExistsAsync(input.ProgressStatusCode, cancellationToken);
            await EnsureResponsibleEmployeeIsProjectMemberAsync(input.ProjectId, input.ResponsibleEmployeeId, cancellationToken);
            await EnsureWeightLimitAsync(null, input.ProjectId, input.WeightPercent, input.IsActive, input.ProgressStatusCode!, cancellationToken);

            var now = DateTime.UtcNow;
            var progress = new ProjectProgress
            {
                ProjectId = input.ProjectId,
                ProgressTypeCode = input.ProgressTypeCode!.Trim(),
                Title = input.Title.Trim(),
                Description = input.Description?.Trim(),
                ResponsibleEmployeeId = input.ResponsibleEmployeeId,
                ProgressStatusCode = input.ProgressStatusCode!.Trim(),
                WeightPercent = input.WeightPercent,
                ProgressPercent = input.ProgressPercent,
                PlannedStartDate = input.PlannedStartDate,
                PlannedEndDate = input.PlannedEndDate,
                ActualStartDate = input.ActualStartDate,
                ActualEndDate = input.ActualEndDate,
                SortOrder = input.SortOrder,
                IsActive = input.IsActive,
                CreatedById = currentEmployeeId,
                CreatedAt = now
            };

            _db.ProjectProgresses.Add(progress);
            await _db.SaveChangesAsync(cancellationToken);

            AddProgressLog(
                progress,
                "CREATE",
                currentEmployeeId,
                now,
                null,
                progress.ProgressPercent,
                null,
                progress.ProgressStatusCode,
                null,
                progress.WeightPercent,
                null,
                progress.ResponsibleEmployeeId,
                null,
                progress.ActualStartDate,
                null,
                progress.ActualEndDate,
                null,
                progress.IsActive,
                "新增專案進度項目");

            await UpdateProjectProgressPercentAsync(input.ProjectId, currentEmployeeId, now, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);

            return progress.Id;
        }

        public async Task UpdateAsync(ProjectProgressEditDto input, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            if (!input.Id.HasValue || input.Id.Value <= 0)
            {
                throw new InvalidOperationException("缺少專案進度識別碼。");
            }

            Validate(input);
            await EnsureProjectExistsAsync(input.ProjectId, cancellationToken);
            await EnsureProgressTypeExistsAsync(input.ProgressTypeCode, cancellationToken);
            await EnsureProgressStatusExistsAsync(input.ProgressStatusCode, cancellationToken);
            await EnsureResponsibleEmployeeIsProjectMemberAsync(input.ProjectId, input.ResponsibleEmployeeId, cancellationToken);
            await EnsureWeightLimitAsync(input.Id.Value, input.ProjectId, input.WeightPercent, input.IsActive, input.ProgressStatusCode!, cancellationToken);

            var progress = await _db.ProjectProgresses
                .FirstOrDefaultAsync(x => x.Id == input.Id.Value && x.DeletedAt == null, cancellationToken);

            if (progress == null)
            {
                throw new KeyNotFoundException("找不到指定的專案進度資料。");
            }

            var originalProjectId = progress.ProjectId;
            var oldProgressPercent = progress.ProgressPercent;
            var oldProgressStatusCode = progress.ProgressStatusCode;
            var oldWeightPercent = progress.WeightPercent;
            var oldResponsibleEmployeeId = progress.ResponsibleEmployeeId;
            var oldActualStartDate = progress.ActualStartDate;
            var oldActualEndDate = progress.ActualEndDate;
            var oldIsActive = progress.IsActive;
            var now = DateTime.UtcNow;

            progress.ProjectId = input.ProjectId;
            progress.ProgressTypeCode = input.ProgressTypeCode!.Trim();
            progress.Title = input.Title.Trim();
            progress.Description = input.Description?.Trim();
            progress.ResponsibleEmployeeId = input.ResponsibleEmployeeId;
            progress.ProgressStatusCode = input.ProgressStatusCode!.Trim();
            progress.WeightPercent = input.WeightPercent;
            progress.ProgressPercent = input.ProgressPercent;
            progress.PlannedStartDate = input.PlannedStartDate;
            progress.PlannedEndDate = input.PlannedEndDate;
            progress.ActualStartDate = input.ActualStartDate;
            progress.ActualEndDate = input.ActualEndDate;
            progress.SortOrder = input.SortOrder;
            progress.IsActive = input.IsActive;
            progress.UpdatedById = currentEmployeeId;
            progress.UpdatedAt = now;

            if (HasImportantProgressChange(
                oldProgressPercent,
                progress.ProgressPercent,
                oldProgressStatusCode,
                progress.ProgressStatusCode,
                oldWeightPercent,
                progress.WeightPercent,
                oldResponsibleEmployeeId,
                progress.ResponsibleEmployeeId,
                oldActualStartDate,
                progress.ActualStartDate,
                oldActualEndDate,
                progress.ActualEndDate,
                oldIsActive,
                progress.IsActive))
            {
                AddProgressLog(
                    progress,
                    "UPDATE",
                    currentEmployeeId,
                    now,
                    oldProgressPercent,
                    progress.ProgressPercent,
                    oldProgressStatusCode,
                    progress.ProgressStatusCode,
                    oldWeightPercent,
                    progress.WeightPercent,
                    oldResponsibleEmployeeId,
                    progress.ResponsibleEmployeeId,
                    oldActualStartDate,
                    progress.ActualStartDate,
                    oldActualEndDate,
                    progress.ActualEndDate,
                    oldIsActive,
                    progress.IsActive,
                    "更新專案進度重點欄位");
            }

            await _db.SaveChangesAsync(cancellationToken);
            await UpdateProjectProgressPercentAsync(originalProjectId, currentEmployeeId, now, cancellationToken);
            if (originalProjectId != input.ProjectId)
            {
                await UpdateProjectProgressPercentAsync(input.ProjectId, currentEmployeeId, now, cancellationToken);
            }
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(int id, int? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var progress = await _db.ProjectProgresses
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);

            if (progress == null)
            {
                throw new KeyNotFoundException("找不到指定的專案進度資料。");
            }

            var projectId = progress.ProjectId;
            var now = DateTime.UtcNow;

            var oldProgressPercent = progress.ProgressPercent;
            var oldProgressStatusCode = progress.ProgressStatusCode;
            var oldWeightPercent = progress.WeightPercent;
            var oldResponsibleEmployeeId = progress.ResponsibleEmployeeId;
            var oldActualStartDate = progress.ActualStartDate;
            var oldActualEndDate = progress.ActualEndDate;
            var oldIsActive = progress.IsActive;

            progress.IsActive = false;
            progress.DeletedById = currentEmployeeId;
            progress.DeletedAt = now;

            AddProgressLog(
                progress,
                "DELETE",
                currentEmployeeId,
                now,
                oldProgressPercent,
                progress.ProgressPercent,
                oldProgressStatusCode,
                progress.ProgressStatusCode,
                oldWeightPercent,
                progress.WeightPercent,
                oldResponsibleEmployeeId,
                progress.ResponsibleEmployeeId,
                oldActualStartDate,
                progress.ActualStartDate,
                oldActualEndDate,
                progress.ActualEndDate,
                oldIsActive,
                progress.IsActive,
                "刪除專案進度項目");

            await _db.SaveChangesAsync(cancellationToken);
            await UpdateProjectProgressPercentAsync(projectId, currentEmployeeId, now, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetProgressTypeOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await GetCodeOptionsAsync(ProgressTypeCodeType, cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetProgressStatusOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await GetCodeOptionsAsync(ProgressStatusCodeType, cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetResponsibleEmployeeOptionsAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var items = await (
                from member in _db.ProjectMembers.AsNoTracking()
                join employee in _db.Employees.AsNoTracking() on member.EmployeeId equals employee.Id
                let hasPrimaryRole = _db.ProjectMemberRoles.Any(role =>
                    role.ProjectMemberId == member.Id &&
                    role.DeletedAt == null &&
                    role.IsActive &&
                    role.IsPrimary)
                where member.ProjectId == projectId && member.DeletedAt == null && member.IsActive && employee.IsActive
                orderby hasPrimaryRole descending, member.SortOrder, employee.DisplayName
                select new LookupOptionDto
                {
                    Id = employee.Id,
                    Code = employee.EmployeeNo ?? string.Empty,
                    Name = employee.DisplayName
                })
                .ToListAsync(cancellationToken);

            return items
                .GroupBy(x => x.Id)
                .Select(x => x.First())
                .ToList();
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


        private IQueryable<ProjectProgressLogListItemDto> GetProgressLogQuery()
        {
            return
                from log in _db.ProjectProgressLogs.AsNoTracking()
                join progress in _db.ProjectProgresses.AsNoTracking() on log.ProjectProgressId equals progress.Id
                join project in _db.Projects.AsNoTracking() on log.ProjectId equals project.Id
                join oldStatus in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == ProgressStatusCodeType) on log.OldProgressStatusCode equals oldStatus.Code into oldStatusJoin
                from oldStatus in oldStatusJoin.DefaultIfEmpty()
                join newStatus in _db.CommonCodes.AsNoTracking().Where(x => x.CodeType == ProgressStatusCodeType) on log.NewProgressStatusCode equals newStatus.Code into newStatusJoin
                from newStatus in newStatusJoin.DefaultIfEmpty()
                join oldResponsible in _db.Employees.AsNoTracking() on log.OldResponsibleEmployeeId equals oldResponsible.Id into oldResponsibleJoin
                from oldResponsible in oldResponsibleJoin.DefaultIfEmpty()
                join newResponsible in _db.Employees.AsNoTracking() on log.NewResponsibleEmployeeId equals newResponsible.Id into newResponsibleJoin
                from newResponsible in newResponsibleJoin.DefaultIfEmpty()
                join changedBy in _db.Employees.AsNoTracking() on log.ChangedById equals changedBy.Id into changedByJoin
                from changedBy in changedByJoin.DefaultIfEmpty()
                select new ProjectProgressLogListItemDto
                {
                    Id = log.Id,
                    ProjectProgressId = log.ProjectProgressId,
                    ProjectId = log.ProjectId,
                    ProjectNo = project.ProjectNo,
                    ProjectName = project.ProjectNameCN,
                    ProgressTitle = progress.Title,
                    ChangeType = log.ChangeType,
                    OldProgressPercent = log.OldProgressPercent,
                    NewProgressPercent = log.NewProgressPercent,
                    OldProgressStatusCode = log.OldProgressStatusCode,
                    NewProgressStatusCode = log.NewProgressStatusCode,
                    OldProgressStatusName = oldStatus != null ? oldStatus.Name : null,
                    NewProgressStatusName = newStatus != null ? newStatus.Name : null,
                    OldWeightPercent = log.OldWeightPercent,
                    NewWeightPercent = log.NewWeightPercent,
                    OldResponsibleEmployeeId = log.OldResponsibleEmployeeId,
                    NewResponsibleEmployeeId = log.NewResponsibleEmployeeId,
                    OldResponsibleEmployeeName = oldResponsible != null ? oldResponsible.DisplayName : null,
                    NewResponsibleEmployeeName = newResponsible != null ? newResponsible.DisplayName : null,
                    OldActualStartDate = log.OldActualStartDate,
                    NewActualStartDate = log.NewActualStartDate,
                    OldActualEndDate = log.OldActualEndDate,
                    NewActualEndDate = log.NewActualEndDate,
                    OldIsActive = log.OldIsActive,
                    NewIsActive = log.NewIsActive,
                    ChangeNote = log.ChangeNote,
                    ChangedById = log.ChangedById,
                    ChangedByName = changedBy != null ? changedBy.DisplayName : null,
                    ChangedAt = log.ChangedAt
                };
        }

        private void AddProgressLog(
            ProjectProgress progress,
            string changeType,
            int? currentEmployeeId,
            DateTime now,
            decimal? oldProgressPercent,
            decimal? newProgressPercent,
            string? oldProgressStatusCode,
            string? newProgressStatusCode,
            decimal? oldWeightPercent,
            decimal? newWeightPercent,
            int? oldResponsibleEmployeeId,
            int? newResponsibleEmployeeId,
            DateTime? oldActualStartDate,
            DateTime? newActualStartDate,
            DateTime? oldActualEndDate,
            DateTime? newActualEndDate,
            bool? oldIsActive,
            bool? newIsActive,
            string changeNote)
        {
            _db.ProjectProgressLogs.Add(new ProjectProgressLog
            {
                ProjectProgressId = progress.Id,
                ProjectId = progress.ProjectId,
                ChangeType = changeType,
                OldProgressPercent = oldProgressPercent,
                NewProgressPercent = newProgressPercent,
                OldProgressStatusCode = oldProgressStatusCode,
                NewProgressStatusCode = newProgressStatusCode,
                OldWeightPercent = oldWeightPercent,
                NewWeightPercent = newWeightPercent,
                OldResponsibleEmployeeId = oldResponsibleEmployeeId,
                NewResponsibleEmployeeId = newResponsibleEmployeeId,
                OldActualStartDate = oldActualStartDate,
                NewActualStartDate = newActualStartDate,
                OldActualEndDate = oldActualEndDate,
                NewActualEndDate = newActualEndDate,
                OldIsActive = oldIsActive,
                NewIsActive = newIsActive,
                ChangeNote = changeNote,
                ChangedById = currentEmployeeId,
                ChangedAt = now
            });
        }

        private static bool HasImportantProgressChange(
            decimal oldProgressPercent,
            decimal newProgressPercent,
            string? oldProgressStatusCode,
            string? newProgressStatusCode,
            decimal oldWeightPercent,
            decimal newWeightPercent,
            int? oldResponsibleEmployeeId,
            int? newResponsibleEmployeeId,
            DateTime? oldActualStartDate,
            DateTime? newActualStartDate,
            DateTime? oldActualEndDate,
            DateTime? newActualEndDate,
            bool oldIsActive,
            bool newIsActive)
        {
            return oldProgressPercent != newProgressPercent
                   || !string.Equals(oldProgressStatusCode, newProgressStatusCode, StringComparison.Ordinal)
                   || oldWeightPercent != newWeightPercent
                   || oldResponsibleEmployeeId != newResponsibleEmployeeId
                   || oldActualStartDate != newActualStartDate
                   || oldActualEndDate != newActualEndDate
                   || oldIsActive != newIsActive;
        }

        private async Task UpdateProjectProgressPercentAsync(int projectId, int? currentEmployeeId, DateTime now, CancellationToken cancellationToken)
        {
            var project = await _db.Projects
                .FirstOrDefaultAsync(x => x.Id == projectId, cancellationToken);

            if (project == null)
            {
                return;
            }

            var total = await _db.ProjectProgresses
                .AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.DeletedAt == null && x.IsActive && x.ProgressStatusCode != ProgressStatusCode.Cancelled)
                .SumAsync(x => x.WeightPercent * x.ProgressPercent / 100m, cancellationToken);

            project.ProgressPercent = Math.Round(total, 2);
            project.LastModifiedBy = currentEmployeeId;
            project.LastModifiedDate = now;
        }

        private async Task EnsureProjectExistsAsync(int projectId, CancellationToken cancellationToken)
        {
            var exists = await _db.Projects
                .AsNoTracking()
                .AnyAsync(x => x.Id == projectId, cancellationToken);

            if (!exists)
            {
                throw new KeyNotFoundException("找不到指定的專案資料。");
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

        private async Task EnsureProgressStatusExistsAsync(string? progressStatusCode, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(progressStatusCode))
            {
                throw new InvalidOperationException("請選擇進度狀態。");
            }

            var exists = await _db.CommonCodes
                .AsNoTracking()
                .AnyAsync(x => x.Code == progressStatusCode.Trim() && x.CodeType == ProgressStatusCodeType && x.IsActive, cancellationToken);

            if (!exists)
            {
                throw new InvalidOperationException("找不到指定的進度狀態，請先建立 PROJECT_PROGRESS_STATUS 代碼。");
            }
        }

        private async Task EnsureResponsibleEmployeeIsProjectMemberAsync(int projectId, int? responsibleEmployeeId, CancellationToken cancellationToken)
        {
            if (!responsibleEmployeeId.HasValue || responsibleEmployeeId.Value <= 0)
            {
                return;
            }

            var exists = await _db.ProjectMembers
                .AsNoTracking()
                .AnyAsync(x => x.ProjectId == projectId && x.EmployeeId == responsibleEmployeeId.Value && x.DeletedAt == null && x.IsActive, cancellationToken);

            if (!exists)
            {
                throw new InvalidOperationException("進度負責人必須是此專案的有效專案成員。請先新增專案成員，再指定為進度負責人。");
            }
        }

        private async Task EnsureWeightLimitAsync(int? id, int projectId, decimal weightPercent, bool isActive, string progressStatusCode, CancellationToken cancellationToken)
        {
            if (!isActive || progressStatusCode == ProgressStatusCode.Cancelled)
            {
                return;
            }

            var currentWeight = await _db.ProjectProgresses
                .AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.DeletedAt == null && x.IsActive && x.ProgressStatusCode != ProgressStatusCode.Cancelled && (!id.HasValue || x.Id != id.Value))
                .SumAsync(x => x.WeightPercent, cancellationToken);

            if (currentWeight + weightPercent > 100m)
            {
                throw new InvalidOperationException($"同一專案的有效進度項目權重總和不可超過 100%。目前其他項目權重合計為 {currentWeight:0.##}%。");
            }
        }

        private static void Validate(ProjectProgressEditDto input)
        {
            if (string.IsNullOrWhiteSpace(input.ProgressTypeCode))
            {
                throw new InvalidOperationException("請選擇進度類型。");
            }

            if (string.IsNullOrWhiteSpace(input.ProgressStatusCode))
            {
                throw new InvalidOperationException("請選擇進度狀態。");
            }

            if (string.IsNullOrWhiteSpace(input.Title))
            {
                throw new InvalidOperationException("請輸入進度項目。");
            }

            if (input.PlannedStartDate.HasValue && input.PlannedEndDate.HasValue && input.PlannedEndDate.Value.Date < input.PlannedStartDate.Value.Date)
            {
                throw new InvalidOperationException("預計完成日不可早於預計開始日。");
            }

            if (input.ActualStartDate.HasValue && input.ActualEndDate.HasValue && input.ActualEndDate.Value.Date < input.ActualStartDate.Value.Date)
            {
                throw new InvalidOperationException("實際完成日不可早於實際開始日。");
            }

            if (input.WeightPercent < 0m || input.WeightPercent > 100m)
            {
                throw new InvalidOperationException("權重必須介於 0 到 100。");
            }

            if (input.ProgressPercent < 0m || input.ProgressPercent > 100m)
            {
                throw new InvalidOperationException("完成率必須介於 0 到 100。");
            }
        }

        private static class ProgressStatusCode
        {
            public const string NotStarted = "NOT_STARTED";
            public const string InProgress = "IN_PROGRESS";
            public const string Delayed = "DELAYED";
            public const string Completed = "COMPLETED";
            public const string Cancelled = "CANCELLED";
        }
    }
}
