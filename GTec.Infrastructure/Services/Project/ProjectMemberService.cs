using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectMemberService : IProjectMemberService
    {
        private const string ProjectMemberRoleCodeType = "PROJECT_MEMBER_ROLE";
        private readonly ApplicationDbContext _db;
        private readonly IProjectAmountSummaryService _amountSummaryService;

        public ProjectMemberService(ApplicationDbContext db, IProjectAmountSummaryService amountSummaryService)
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

        public async Task<IReadOnlyList<ProjectMemberListItemDto>> GetListByProjectIdAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var members = await (
                from m in _db.ProjectMembers.AsNoTracking()
                join e in _db.Employees.AsNoTracking() on m.EmployeeId equals e.Id
                join dept in _db.Departments.AsNoTracking() on e.DepartmentId equals dept.DepartmentCode into deptJoin
                from dept in deptJoin.DefaultIfEmpty()
                where m.ProjectId == projectId && m.DeletedAt == null
                orderby m.SortOrder, e.DisplayName, m.Id
                select new ProjectMemberListItemDto
                {
                    Id = m.Id,
                    ProjectId = m.ProjectId,
                    EmployeeId = m.EmployeeId,
                    EmployeeNo = e.EmployeeNo ?? string.Empty,
                    EmployeeName = e.DisplayName,
                    EmployeeEmail = e.Email,
                    DepartmentId = e.DepartmentId,
                    DepartmentName = dept != null ? dept.DepartmentName : e.DepartmentId,
                    JobTitle = e.JobTitle,
                    StartDate = m.StartDate,
                    EndDate = m.EndDate,
                    Description = m.Description,
                    SortOrder = m.SortOrder,
                    IsActive = m.IsActive
                })
                .ToListAsync(cancellationToken);

            if (members.Count == 0)
            {
                return members;
            }

            var memberIds = members.Select(x => x.Id).ToArray();
            var roles = await (
                from assignment in _db.ProjectMemberRoles.AsNoTracking()
                join role in _db.CommonCodes.AsNoTracking() on assignment.MemberRoleId equals role.Id
                where memberIds.Contains(assignment.ProjectMemberId)
                      && assignment.DeletedAt == null
                      && role.CodeType == ProjectMemberRoleCodeType
                orderby assignment.ProjectMemberId, assignment.IsPrimary descending, role.SortOrder, role.Name
                select new
                {
                    assignment.ProjectMemberId,
                    Role = new ProjectMemberRoleListItemDto
                    {
                        Id = assignment.Id,
                        MemberRoleId = role.Id,
                        MemberRoleCode = role.Code,
                        MemberRoleName = role.Name,
                        IsPrimary = assignment.IsPrimary,
                        IsActive = assignment.IsActive
                    }
                })
                .ToListAsync(cancellationToken);

            var rolesByMemberId = roles
                .GroupBy(x => x.ProjectMemberId)
                .ToDictionary(x => x.Key, x => x.Select(y => y.Role).ToList());

            foreach (var member in members)
            {
                if (rolesByMemberId.TryGetValue(member.Id, out var memberRoles))
                {
                    member.MemberRoles = memberRoles;
                }
            }

            var projectManagerEmployeeId = await _db.Projects
                .AsNoTracking()
                .Where(x => x.Id == projectId)
                .Select(x => x.ProjectManagerID)
                .FirstOrDefaultAsync(cancellationToken);

            ApplyProjectManagerDeletionPolicy(members, projectManagerEmployeeId);
            return members;
        }

        public async Task<ProjectMemberEditDto> GetForCreateAsync(int projectId, CancellationToken cancellationToken = default)
        {
            await EnsureProjectExistsAsync(projectId, cancellationToken);

            var nextSortOrder = await _db.ProjectMembers
                .AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.DeletedAt == null)
                .Select(x => (int?)x.SortOrder)
                .MaxAsync(cancellationToken) ?? 0;

            return new ProjectMemberEditDto
            {
                ProjectId = projectId,
                SortOrder = nextSortOrder + 10,
                IsActive = true
            };
        }

        public async Task<ProjectMemberEditDto> GetForEditAsync(long id, CancellationToken cancellationToken = default)
        {
            var member = await _db.ProjectMembers
                .AsNoTracking()
                .Where(x => x.Id == id && x.DeletedAt == null)
                .Select(x => new ProjectMemberEditDto
                {
                    Id = x.Id,
                    ProjectId = x.ProjectId,
                    EmployeeId = x.EmployeeId,
                    StartDate = x.StartDate,
                    EndDate = x.EndDate,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (member == null)
            {
                throw new KeyNotFoundException("找不到指定的專案成員資料。");
            }

            var assignments = await _db.ProjectMemberRoles
                .AsNoTracking()
                .Where(x => x.ProjectMemberId == id && x.DeletedAt == null)
                .OrderBy(x => x.Id)
                .Select(x => new { x.MemberRoleId, x.IsPrimary })
                .ToListAsync(cancellationToken);

            member.MemberRoleIds = assignments.Select(x => x.MemberRoleId).Distinct().ToList();
            member.PrimaryMemberRoleIds = assignments.Where(x => x.IsPrimary).Select(x => x.MemberRoleId).Distinct().ToList();
            return member;
        }

        public async Task<long> CreateAsync(ProjectMemberEditDto input, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            ValidateDateRange(input);
            await EnsureProjectExistsAsync(input.ProjectId, cancellationToken);
            await EnsureEmployeeExistsAsync(input.EmployeeId, cancellationToken);

            var roleDefinitions = await GetRoleDefinitionsAsync(cancellationToken);
            var selection = ValidateRoleSelection(input, roleDefinitions);

            await EnsureMemberNotDuplicatedAsync(null, input.ProjectId, input.EmployeeId!.Value, cancellationToken);
            await EnsurePrimaryRolesNotDuplicatedAsync(null, input.ProjectId, selection.PrimaryRoleIds, input.IsActive, cancellationToken);

            var now = DateTime.UtcNow;
            var mirrorRole = ResolveLegacyMirrorRole(selection, roleDefinitions);
            var member = new ProjectMember
            {
                ProjectId = input.ProjectId,
                EmployeeId = input.EmployeeId.Value,
                MemberRoleId = mirrorRole.Id,
                IsPrimary = selection.PrimaryRoleIds.Contains(mirrorRole.Id),
                StartDate = input.StartDate,
                EndDate = input.EndDate,
                Description = input.Description?.Trim(),
                SortOrder = input.SortOrder,
                IsActive = input.IsActive,
                CreatedById = currentEmployeeId,
                CreatedAt = now
            };

            foreach (var roleId in selection.RoleIds)
            {
                member.ProjectMemberRoles.Add(new ProjectMemberRole
                {
                    MemberRoleId = roleId,
                    IsPrimary = selection.PrimaryRoleIds.Contains(roleId),
                    IsActive = input.IsActive,
                    CreatedById = currentEmployeeId,
                    CreatedAt = now
                });
            }

            _db.ProjectMembers.Add(member);

            if (input.IsActive)
            {
                await ApplyProjectMasterFromPrimaryRolesAsync(
                    input.ProjectId,
                    input.EmployeeId.Value,
                    selection.PrimaryRoleIds,
                    roleDefinitions,
                    currentEmployeeId,
                    now,
                    cancellationToken);
            }

            await _db.SaveChangesAsync(cancellationToken);
            return member.Id;
        }

        public async Task UpdateAsync(ProjectMemberEditDto input, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            if (!input.Id.HasValue || input.Id.Value <= 0)
            {
                throw new InvalidOperationException("缺少專案成員識別碼。");
            }

            ValidateDateRange(input);
            await EnsureProjectExistsAsync(input.ProjectId, cancellationToken);
            await EnsureEmployeeExistsAsync(input.EmployeeId, cancellationToken);

            var roleDefinitions = await GetRoleDefinitionsAsync(cancellationToken);
            var selection = ValidateRoleSelection(input, roleDefinitions);

            await EnsureMemberNotDuplicatedAsync(input.Id.Value, input.ProjectId, input.EmployeeId!.Value, cancellationToken);
            await EnsurePrimaryRolesNotDuplicatedAsync(input.Id.Value, input.ProjectId, selection.PrimaryRoleIds, input.IsActive, cancellationToken);

            var member = await _db.ProjectMembers
                .Include(x => x.ProjectMemberRoles)
                .FirstOrDefaultAsync(x => x.Id == input.Id.Value && x.DeletedAt == null, cancellationToken);

            if (member == null)
            {
                throw new KeyNotFoundException("找不到指定的專案成員資料。");
            }

            await EnsureProjectManagerRemainsAfterUpdateAsync(
                member,
                input,
                selection,
                roleDefinitions,
                cancellationToken);

            var now = DateTime.UtcNow;
            var originalProjectId = member.ProjectId;
            var originalEmployeeId = member.EmployeeId;
            var originalPrimaryRoleIds = member.ProjectMemberRoles
                .Where(x => x.DeletedAt == null && x.IsActive && x.IsPrimary)
                .Select(x => x.MemberRoleId)
                .Distinct()
                .ToArray();

            if (member.IsActive && originalPrimaryRoleIds.Length > 0)
            {
                await ClearProjectMasterFromPrimaryRolesAsync(
                    originalProjectId,
                    originalEmployeeId,
                    originalPrimaryRoleIds,
                    roleDefinitions,
                    currentEmployeeId,
                    now,
                    cancellationToken);
            }

            member.ProjectId = input.ProjectId;
            member.EmployeeId = input.EmployeeId.Value;
            member.StartDate = input.StartDate;
            member.EndDate = input.EndDate;
            member.Description = input.Description?.Trim();
            member.SortOrder = input.SortOrder;
            member.IsActive = input.IsActive;
            member.UpdatedById = currentEmployeeId;
            member.UpdatedAt = now;

            var activeAssignments = member.ProjectMemberRoles
                .Where(x => x.DeletedAt == null)
                .ToDictionary(x => x.MemberRoleId);

            foreach (var assignment in activeAssignments.Values.Where(x => !selection.RoleIds.Contains(x.MemberRoleId)))
            {
                assignment.IsPrimary = false;
                assignment.IsActive = false;
                assignment.UpdatedById = currentEmployeeId;
                assignment.UpdatedAt = now;
                assignment.DeletedById = currentEmployeeId;
                assignment.DeletedAt = now;
            }

            foreach (var roleId in selection.RoleIds)
            {
                if (activeAssignments.TryGetValue(roleId, out var assignment))
                {
                    assignment.IsPrimary = selection.PrimaryRoleIds.Contains(roleId);
                    assignment.IsActive = input.IsActive;
                    assignment.UpdatedById = currentEmployeeId;
                    assignment.UpdatedAt = now;
                }
                else
                {
                    member.ProjectMemberRoles.Add(new ProjectMemberRole
                    {
                        MemberRoleId = roleId,
                        IsPrimary = selection.PrimaryRoleIds.Contains(roleId),
                        IsActive = input.IsActive,
                        CreatedById = currentEmployeeId,
                        CreatedAt = now
                    });
                }
            }

            var mirrorRole = ResolveLegacyMirrorRole(selection, roleDefinitions);
            member.MemberRoleId = mirrorRole.Id;
            member.IsPrimary = selection.PrimaryRoleIds.Contains(mirrorRole.Id);

            if (input.IsActive)
            {
                await ApplyProjectMasterFromPrimaryRolesAsync(
                    input.ProjectId,
                    input.EmployeeId.Value,
                    selection.PrimaryRoleIds,
                    roleDefinitions,
                    currentEmployeeId,
                    now,
                    cancellationToken);
            }

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(long id, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var member = await _db.ProjectMembers
                .Include(x => x.ProjectMemberRoles)
                .FirstOrDefaultAsync(x => x.Id == id && x.DeletedAt == null, cancellationToken);

            if (member == null)
            {
                throw new KeyNotFoundException("找不到指定的專案成員資料。");
            }

            var now = DateTime.UtcNow;
            var roleDefinitions = await GetRoleDefinitionsAsync(cancellationToken);
            await EnsureProjectMemberCanBeDeletedAsync(member, roleDefinitions, cancellationToken);

            var primaryRoleIds = member.ProjectMemberRoles
                .Where(x => x.DeletedAt == null && x.IsActive && x.IsPrimary)
                .Select(x => x.MemberRoleId)
                .Distinct()
                .ToArray();

            if (member.IsActive && primaryRoleIds.Length > 0)
            {
                await ClearProjectMasterFromPrimaryRolesAsync(
                    member.ProjectId,
                    member.EmployeeId,
                    primaryRoleIds,
                    roleDefinitions,
                    currentEmployeeId,
                    now,
                    cancellationToken);
            }

            foreach (var assignment in member.ProjectMemberRoles.Where(x => x.DeletedAt == null))
            {
                assignment.IsPrimary = false;
                assignment.IsActive = false;
                assignment.UpdatedById = currentEmployeeId;
                assignment.UpdatedAt = now;
                assignment.DeletedById = currentEmployeeId;
                assignment.DeletedAt = now;
            }

            member.IsPrimary = false;
            member.IsActive = false;
            member.UpdatedById = currentEmployeeId;
            member.UpdatedAt = now;
            member.DeletedById = currentEmployeeId;
            member.DeletedAt = now;

            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<LookupOptionDto>> GetMemberRoleOptionsAsync(CancellationToken cancellationToken = default)
        {
            return await _db.CommonCodes
                .AsNoTracking()
                .Where(x => x.CodeType == ProjectMemberRoleCodeType && x.IsActive)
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

        public async Task<IReadOnlyList<LookupOptionDto>> SearchEmployeeLookupOptionsAsync(string? keyword, int take = 20, CancellationToken cancellationToken = default)
        {
            take = take <= 0 ? 20 : Math.Min(take, 50);
            keyword = keyword?.Trim();

            var query = _db.Employees
                .AsNoTracking()
                .Where(x => x.IsActive);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    x.DisplayName.Contains(keyword) ||
                    x.Email.Contains(keyword) ||
                    (x.EmployeeNo != null && x.EmployeeNo.Contains(keyword)) ||
                    (x.JobTitle != null && x.JobTitle.Contains(keyword)));
            }

            return await query
                .OrderBy(x => x.DisplayName)
                .Take(take)
                .Select(x => new LookupOptionDto
                {
                    Id = x.Id,
                    Code = x.EmployeeNo ?? string.Empty,
                    Name = x.DisplayName
                })
                .ToListAsync(cancellationToken);
        }

        public async Task<LookupOptionDto?> GetEmployeeLookupOptionByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _db.Employees
                .AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new LookupOptionDto
                {
                    Id = x.Id,
                    Code = x.EmployeeNo ?? string.Empty,
                    Name = x.DisplayName
                })
                .FirstOrDefaultAsync(cancellationToken);
        }

        private async Task<IReadOnlyDictionary<int, RoleDefinition>> GetRoleDefinitionsAsync(CancellationToken cancellationToken)
        {
            return await _db.CommonCodes
                .AsNoTracking()
                .Where(x => x.CodeType == ProjectMemberRoleCodeType)
                .Select(x => new RoleDefinition(x.Id, x.Code, x.Name, x.SortOrder, x.IsActive))
                .ToDictionaryAsync(x => x.Id, cancellationToken);
        }

        private static RoleSelection ValidateRoleSelection(
            ProjectMemberEditDto input,
            IReadOnlyDictionary<int, RoleDefinition> roleDefinitions)
        {
            var roleIds = (input.MemberRoleIds ?? new List<int>())
                .Where(x => x > 0)
                .Distinct()
                .ToArray();

            if (roleIds.Length == 0)
            {
                throw new InvalidOperationException("請至少選擇一個專案角色。");
            }

            var invalidRoleId = roleIds.FirstOrDefault(x => !roleDefinitions.TryGetValue(x, out var role) || !role.IsActive);
            if (invalidRoleId > 0)
            {
                throw new InvalidOperationException("找不到指定的專案角色，或角色已停用。請先確認 PROJECT_MEMBER_ROLE 代碼。");
            }

            var primaryRoleIds = (input.PrimaryMemberRoleIds ?? new List<int>())
                .Where(x => x > 0)
                .Distinct()
                .ToArray();

            if (primaryRoleIds.Any(x => !roleIds.Contains(x)))
            {
                throw new InvalidOperationException("主要負責角色必須先勾選為此成員的專案角色。");
            }

            return new RoleSelection(roleIds, primaryRoleIds);
        }

        private static RoleDefinition ResolveLegacyMirrorRole(
            RoleSelection selection,
            IReadOnlyDictionary<int, RoleDefinition> roleDefinitions)
        {
            var preferredRoleIds = selection.PrimaryRoleIds.Length > 0
                ? selection.PrimaryRoleIds
                : selection.RoleIds;

            return preferredRoleIds
                .Select(x => roleDefinitions[x])
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .First();
        }

        private async Task EnsureMemberNotDuplicatedAsync(long? id, int projectId, int employeeId, CancellationToken cancellationToken)
        {
            var duplicated = await _db.ProjectMembers
                .AsNoTracking()
                .AnyAsync(x =>
                    x.DeletedAt == null &&
                    x.ProjectId == projectId &&
                    x.EmployeeId == employeeId &&
                    (!id.HasValue || x.Id != id.Value), cancellationToken);

            if (duplicated)
            {
                throw new InvalidOperationException("此員工已是專案成員，請編輯既有成員並直接增加角色。");
            }
        }

        private async Task EnsurePrimaryRolesNotDuplicatedAsync(
            long? projectMemberId,
            int projectId,
            IReadOnlyCollection<int> primaryRoleIds,
            bool memberIsActive,
            CancellationToken cancellationToken)
        {
            if (!memberIsActive || primaryRoleIds.Count == 0)
            {
                return;
            }

            var duplicatedRoleIds = await (
                from assignment in _db.ProjectMemberRoles.AsNoTracking()
                join member in _db.ProjectMembers.AsNoTracking() on assignment.ProjectMemberId equals member.Id
                where member.ProjectId == projectId
                      && member.DeletedAt == null
                      && member.IsActive
                      && assignment.DeletedAt == null
                      && assignment.IsActive
                      && assignment.IsPrimary
                      && primaryRoleIds.Contains(assignment.MemberRoleId)
                      && (!projectMemberId.HasValue || member.Id != projectMemberId.Value)
                select assignment.MemberRoleId)
                .Distinct()
                .ToListAsync(cancellationToken);

            if (duplicatedRoleIds.Count == 0)
            {
                return;
            }

            var roleNames = await _db.CommonCodes
                .AsNoTracking()
                .Where(x => duplicatedRoleIds.Contains(x.Id))
                .OrderBy(x => x.SortOrder)
                .Select(x => x.Name)
                .ToListAsync(cancellationToken);

            throw new InvalidOperationException($"同一專案、同一角色只能設定一位主要負責人：{string.Join("、", roleNames)}。");
        }

        private async Task ApplyProjectMasterFromPrimaryRolesAsync(
            int projectId,
            int employeeId,
            IReadOnlyCollection<int> primaryRoleIds,
            IReadOnlyDictionary<int, RoleDefinition> roleDefinitions,
            long? currentEmployeeId,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var coreRoles = primaryRoleIds
                .Where(roleDefinitions.ContainsKey)
                .Select(x => roleDefinitions[x])
                .Where(x => IsCoreProjectMemberRole(x.Code))
                .ToArray();

            if (coreRoles.Length == 0)
            {
                return;
            }

            var project = await _db.Projects.FirstOrDefaultAsync(x => x.Id == projectId, cancellationToken);
            if (project == null)
            {
                throw new KeyNotFoundException("找不到指定的專案資料。");
            }

            foreach (var role in coreRoles)
            {
                SetProjectCoreEmployee(project, role.Code, employeeId);
            }

            project.LastModifiedBy = currentEmployeeId;
            project.LastModifiedDate = now;
        }

        private async Task ClearProjectMasterFromPrimaryRolesAsync(
            int projectId,
            int employeeId,
            IReadOnlyCollection<int> primaryRoleIds,
            IReadOnlyDictionary<int, RoleDefinition> roleDefinitions,
            long? currentEmployeeId,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var coreRoles = primaryRoleIds
                .Where(roleDefinitions.ContainsKey)
                .Select(x => roleDefinitions[x])
                .Where(x => IsCoreProjectMemberRole(x.Code))
                .ToArray();

            if (coreRoles.Length == 0)
            {
                return;
            }

            var project = await _db.Projects.FirstOrDefaultAsync(x => x.Id == projectId, cancellationToken);
            if (project == null)
            {
                throw new KeyNotFoundException("找不到指定的專案資料。");
            }

            var changed = false;
            foreach (var role in coreRoles)
            {
                if (GetProjectCoreEmployee(project, role.Code) != employeeId)
                {
                    continue;
                }

                SetProjectCoreEmployee(project, role.Code, null);
                changed = true;
            }

            if (changed)
            {
                project.LastModifiedBy = currentEmployeeId;
                project.LastModifiedDate = now;
            }
        }

        private static bool IsCoreProjectMemberRole(string? roleCode)
        {
            return roleCode is CoreProjectMemberRole.ProjectManager
                or CoreProjectMemberRole.SiteManager
                or CoreProjectMemberRole.Assistant
                or CoreProjectMemberRole.Engineer;
        }

        private static long? GetProjectCoreEmployee(GTec.Domain.Entities.Project project, string? roleCode)
        {
            return roleCode switch
            {
                CoreProjectMemberRole.ProjectManager => project.ProjectManagerID,
                CoreProjectMemberRole.SiteManager => project.SiteManagerID,
                CoreProjectMemberRole.Assistant => project.ProjectAssistantID,
                CoreProjectMemberRole.Engineer => project.ProjectEngineerID,
                _ => null
            };
        }

        private static void SetProjectCoreEmployee(GTec.Domain.Entities.Project project, string? roleCode, int? employeeId)
        {
            var value = employeeId.HasValue ? (long?)employeeId.Value : null;

            switch (roleCode)
            {
                case CoreProjectMemberRole.ProjectManager:
                    project.ProjectManagerID = value;
                    break;
                case CoreProjectMemberRole.SiteManager:
                    project.SiteManagerID = value;
                    break;
                case CoreProjectMemberRole.Assistant:
                    project.ProjectAssistantID = value;
                    break;
                case CoreProjectMemberRole.Engineer:
                    project.ProjectEngineerID = value;
                    break;
            }
        }

        private static void ApplyProjectManagerDeletionPolicy(
            IReadOnlyList<ProjectMemberListItemDto> members,
            long? projectManagerEmployeeId)
        {
            var today = GetTaipeiToday();
            var effectiveProjectManagerCount = members.Count(x =>
                x.IsActive
                && IsDateEffective(x.StartDate, x.EndDate, today)
                && x.MemberRoles.Any(role =>
                    role.IsActive
                    && string.Equals(role.MemberRoleCode, CoreProjectMemberRole.ProjectManager, StringComparison.OrdinalIgnoreCase)));

            foreach (var member in members)
            {
                var projectManagerRoles = member.MemberRoles
                    .Where(role => role.IsActive
                        && string.Equals(role.MemberRoleCode, CoreProjectMemberRole.ProjectManager, StringComparison.OrdinalIgnoreCase))
                    .ToArray();

                member.IsPrimaryProjectManager = projectManagerRoles.Any(role => role.IsPrimary)
                    || (projectManagerEmployeeId.HasValue && projectManagerEmployeeId.Value == member.EmployeeId);
                member.IsEffectiveProjectManager = member.IsActive
                    && IsDateEffective(member.StartDate, member.EndDate, today)
                    && projectManagerRoles.Length > 0;

                if (member.IsPrimaryProjectManager)
                {
                    member.CanDelete = false;
                    member.DeleteBlockedReason = "此成員是專案經理的主要負責人，請先新增另一位專案經理、轉移主要負責人後再刪除。";
                }
                else if (member.IsEffectiveProjectManager && effectiveProjectManagerCount <= 1)
                {
                    member.CanDelete = false;
                    member.DeleteBlockedReason = "專案至少必須保留一位有效專案經理，請先新增另一位專案經理後再刪除。";
                }
                else
                {
                    member.CanDelete = true;
                    member.DeleteBlockedReason = null;
                }
            }
        }

        private async Task EnsureProjectMemberCanBeDeletedAsync(
            ProjectMember member,
            IReadOnlyDictionary<int, RoleDefinition> roleDefinitions,
            CancellationToken cancellationToken)
        {
            var projectManagerRole = roleDefinitions.Values.FirstOrDefault(x =>
                string.Equals(x.Code, CoreProjectMemberRole.ProjectManager, StringComparison.OrdinalIgnoreCase));

            if (projectManagerRole == null)
            {
                return;
            }

            var activeProjectManagerAssignments = member.ProjectMemberRoles
                .Where(x => x.DeletedAt == null
                    && x.IsActive
                    && x.MemberRoleId == projectManagerRole.Id)
                .ToArray();

            var isProjectMasterManager = await _db.Projects
                .AsNoTracking()
                .AnyAsync(x => x.Id == member.ProjectId && x.ProjectManagerID == member.EmployeeId, cancellationToken);

            if (activeProjectManagerAssignments.Any(x => x.IsPrimary) || isProjectMasterManager)
            {
                throw new InvalidOperationException(
                    "此成員是專案經理的主要負責人，請先新增另一位專案經理，取消本成員的主要負責人並完成轉移後再刪除。");
            }

            var today = GetTaipeiToday();
            if (!IsEffectiveMember(member, today) || activeProjectManagerAssignments.Length == 0)
            {
                return;
            }

            var hasOtherEffectiveProjectManager = await HasOtherEffectiveProjectManagerAsync(
                member.ProjectId,
                member.Id,
                projectManagerRole.Id,
                today,
                cancellationToken);

            if (!hasOtherEffectiveProjectManager)
            {
                throw new InvalidOperationException(
                    "專案至少必須保留一位有效專案經理，請先新增另一位專案經理後再刪除本成員。");
            }
        }

        private async Task EnsureProjectManagerRemainsAfterUpdateAsync(
            ProjectMember member,
            ProjectMemberEditDto input,
            RoleSelection selection,
            IReadOnlyDictionary<int, RoleDefinition> roleDefinitions,
            CancellationToken cancellationToken)
        {
            var projectManagerRole = roleDefinitions.Values.FirstOrDefault(x =>
                string.Equals(x.Code, CoreProjectMemberRole.ProjectManager, StringComparison.OrdinalIgnoreCase));

            if (projectManagerRole == null)
            {
                return;
            }

            var today = GetTaipeiToday();
            var isProjectMasterManager = await _db.Projects
                .AsNoTracking()
                .AnyAsync(x => x.Id == member.ProjectId && x.ProjectManagerID == member.EmployeeId, cancellationToken);

            var currentlyEffectiveProjectManager = IsEffectiveMember(member, today)
                && (isProjectMasterManager || member.ProjectMemberRoles.Any(x =>
                    x.DeletedAt == null
                    && x.IsActive
                    && x.MemberRoleId == projectManagerRole.Id));

            if (!currentlyEffectiveProjectManager)
            {
                return;
            }

            var remainsEffectiveProjectManager = input.ProjectId == member.ProjectId
                && input.IsActive
                && IsDateEffective(input.StartDate, input.EndDate, today)
                && selection.RoleIds.Contains(projectManagerRole.Id);

            if (remainsEffectiveProjectManager)
            {
                return;
            }

            var hasOtherEffectiveProjectManager = await HasOtherEffectiveProjectManagerAsync(
                member.ProjectId,
                member.Id,
                projectManagerRole.Id,
                today,
                cancellationToken);

            if (!hasOtherEffectiveProjectManager)
            {
                throw new InvalidOperationException(
                    "此成員是專案目前唯一的有效專案經理，不能移除 PM 角色、停用成員或將參與期間改為失效；請先新增另一位專案經理。");
            }
        }

        private Task<bool> HasOtherEffectiveProjectManagerAsync(
            int projectId,
            long excludedProjectMemberId,
            int projectManagerRoleId,
            DateTime today,
            CancellationToken cancellationToken)
        {
            return (
                from member in _db.ProjectMembers.AsNoTracking()
                join assignment in _db.ProjectMemberRoles.AsNoTracking()
                    on member.Id equals assignment.ProjectMemberId
                where member.ProjectId == projectId
                      && member.Id != excludedProjectMemberId
                      && member.DeletedAt == null
                      && member.IsActive
                      && (!member.StartDate.HasValue || member.StartDate.Value.Date <= today)
                      && (!member.EndDate.HasValue || member.EndDate.Value.Date >= today)
                      && assignment.DeletedAt == null
                      && assignment.IsActive
                      && assignment.MemberRoleId == projectManagerRoleId
                select member.Id)
                .AnyAsync(cancellationToken);
        }

        private static bool IsEffectiveMember(ProjectMember member, DateTime today)
        {
            return member.IsActive && IsDateEffective(member.StartDate, member.EndDate, today);
        }

        private static bool IsDateEffective(DateTime? startDate, DateTime? endDate, DateTime today)
        {
            return (!startDate.HasValue || startDate.Value.Date <= today)
                && (!endDate.HasValue || endDate.Value.Date >= today);
        }

        private static DateTime GetTaipeiToday()
        {
            try
            {
                var timeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei");
                return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone).Date;
            }
            catch (TimeZoneNotFoundException)
            {
                return DateTime.UtcNow.AddHours(8).Date;
            }
            catch (InvalidTimeZoneException)
            {
                return DateTime.UtcNow.AddHours(8).Date;
            }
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

        private async Task EnsureEmployeeExistsAsync(int? employeeId, CancellationToken cancellationToken)
        {
            if (!employeeId.HasValue || employeeId.Value <= 0)
            {
                throw new InvalidOperationException("請選擇員工。");
            }

            var exists = await _db.Employees
                .AsNoTracking()
                .AnyAsync(x => x.Id == employeeId.Value && x.IsActive, cancellationToken);

            if (!exists)
            {
                throw new InvalidOperationException("找不到指定的員工，或員工已停用。");
            }
        }

        private static class CoreProjectMemberRole
        {
            public const string ProjectManager = "PM";
            public const string SiteManager = "SITE_MANAGER";
            public const string Assistant = "ASSISTANT";
            public const string Engineer = "ENGINEER";
        }

        private static void ValidateDateRange(ProjectMemberEditDto input)
        {
            if (input.StartDate.HasValue && input.EndDate.HasValue && input.EndDate.Value.Date < input.StartDate.Value.Date)
            {
                throw new InvalidOperationException("結束日期不可早於開始日期。");
            }
        }

        private sealed record RoleDefinition(int Id, string Code, string Name, int SortOrder, bool IsActive);
        private sealed record RoleSelection(int[] RoleIds, int[] PrimaryRoleIds);
    }
}
