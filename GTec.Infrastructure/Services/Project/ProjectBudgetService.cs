using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectBudgetService : IProjectBudgetService
    {
        private const string BudgetStatusCodeType = "PROJECT_BUDGET_STATUS";
        private const string ParentCategoryCodeType = "PROJECT_BUDGET_PARENT_CATEGORY";
        private const string CategoryCodeType = "PROJECT_BUDGET_CATEGORY";
        private const string ApprovalStatusCodeType = "PROJECT_BUDGET_APPROVAL_STATUS";
        private const string StatusDraft = "DRAFT";
        private const string StatusSubmitted = "SUBMITTED";
        private const string StatusApproved = "APPROVED";
        private const string StatusLocked = "LOCKED";
        private const string StatusCancelled = "CANCELLED";

        private readonly ApplicationDbContext _db;
        private readonly IProjectAmountSummaryService _amountSummaryService;

        public ProjectBudgetService(ApplicationDbContext db, IProjectAmountSummaryService amountSummaryService)
        {
            _db = db;
            _amountSummaryService = amountSummaryService;
        }

        public async Task<ProjectBudgetIndexDto> GetIndexAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == projectId, cancellationToken);
            if (project == null)
            {
                throw new KeyNotFoundException("找不到指定的專案資料。");
            }

            var rows = await _db.ProjectBudgets.AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.IsActive && x.DeletedAt == null)
                .OrderByDescending(x => x.IsCurrent)
                .ThenByDescending(x => x.BudgetVersion)
                .ThenByDescending(x => x.BudgetDate)
                .ThenByDescending(x => x.CreatedAt)
                .ToListAsync(cancellationToken);

            var budgetIds = rows.Select(b => b.Id).ToList();
            var items = budgetIds.Count == 0
                ? new List<ProjectBudgetItem>()
                : await _db.ProjectBudgetItems.AsNoTracking()
                    .Where(x => budgetIds.Contains(x.ProjectBudgetId) && x.IsActive && x.DeletedAt == null)
                    .ToListAsync(cancellationToken);

            var statusMap = await GetNameMapAsync(BudgetStatusCodeType, cancellationToken);

            return new ProjectBudgetIndexDto
            {
                ProjectId = project.Id,
                ProjectNo = project.ProjectNo,
                ProjectNameCN = project.ProjectNameCN,
                Budgets = rows.Select(x => ToListItem(x, project, items.Where(i => i.ProjectBudgetId == x.Id).ToList(), statusMap)).ToList()
            };
        }

        public async Task<ProjectBudgetDetailDto?> GetDetailAsync(int id, CancellationToken cancellationToken = default)
        {
            var budget = await _db.ProjectBudgets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.IsActive && x.DeletedAt == null, cancellationToken);
            if (budget == null)
            {
                return null;
            }

            var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == budget.ProjectId, cancellationToken);
            if (project == null)
            {
                return null;
            }

            var items = await _db.ProjectBudgetItems.AsNoTracking()
                .Where(x => x.ProjectBudgetId == budget.Id && x.IsActive && x.DeletedAt == null)
                .OrderBy(x => x.ParentCategoryCode)
                .ThenBy(x => x.CategoryCode)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);

            var statusMap = await GetNameMapAsync(BudgetStatusCodeType, cancellationToken);
            var parentMap = await GetNameMapAsync(ParentCategoryCodeType, cancellationToken);
            var categoryMap = await GetNameMapAsync(CategoryCodeType, cancellationToken);
            var approvalMap = await GetNameMapAsync(ApprovalStatusCodeType, cancellationToken);
            var amountSummary = await _amountSummaryService.GetSummaryAsync(project.Id, cancellationToken);
            var contractAmount = budget.ContractAmountSnapshot ?? amountSummary.RevenueContractAmount;
            var totalCost = items.Sum(x => x.TotalCost);
            var accumulated = items.Sum(x => x.AccumulatedCost);
            var remaining = items.Sum(CalcRemainingAmount);
            var variance = items.Sum(CalcVarianceAmount);
            var grossProfit = contractAmount - totalCost;

            var projectDto = ToProjectDto(project);
            projectDto.BudgetAmount = amountSummary.BudgetAmount;
            projectDto.BudgetAmountSummary = amountSummary.BudgetAmount;
            projectDto.ContractAmountOrig = amountSummary.RevenueOriginalContractAmount;
            projectDto.ContractAmountLocal = amountSummary.RevenueContractAmount;
            projectDto.OriginalContractAmountSummary = amountSummary.RevenueOriginalContractAmount;
            projectDto.CurrentContractAmountSummary = amountSummary.RevenueContractAmount;
            projectDto.EffectiveContractCount = amountSummary.EffectiveContractCount;
            projectDto.CurrentBudgetItemCount = amountSummary.CurrentBudgetItemCount;
            projectDto.CurrentBudgetReference = amountSummary.CurrentBudgetReference;
            projectDto.GrossMarginRate = amountSummary.BudgetGrossMarginRate;

            var summaries = items
                .GroupBy(x => new { x.ParentCategoryCode, x.CategoryCode })
                .Select(g =>
                {
                    var groupTotal = g.Sum(x => x.TotalCost);
                    var groupAccumulated = g.Sum(x => x.AccumulatedCost);
                    var groupRemaining = g.Sum(CalcRemainingAmount);
                    var groupVariance = g.Sum(CalcVarianceAmount);
                    return new ProjectBudgetCategorySummaryDto
                    {
                        ParentCategoryCode = g.Key.ParentCategoryCode,
                        ParentCategoryName = GetName(g.Key.ParentCategoryCode, parentMap),
                        CategoryCode = g.Key.CategoryCode,
                        CategoryName = GetName(g.Key.CategoryCode, categoryMap),
                        TotalCost = groupTotal,
                        AccumulatedCost = groupAccumulated,
                        RemainingAmount = groupRemaining,
                        VarianceAmount = groupVariance,
                        CompletionRate = groupTotal == 0m ? 0m : Math.Round(groupAccumulated / groupTotal * 100m, 2),
                        ItemCount = g.Count()
                    };
                })
                .OrderBy(x => GetCategorySort(x.ParentCategoryCode))
                .ThenBy(x => GetCategorySort(x.CategoryCode))
                .ToList();

            return new ProjectBudgetDetailDto
            {
                Project = projectDto,
                Id = budget.Id,
                ProjectId = project.Id,
                ProjectNo = project.ProjectNo,
                ProjectNameCN = project.ProjectNameCN,
                BudgetNo = budget.BudgetNo,
                BudgetName = budget.BudgetName,
                BudgetVersion = budget.BudgetVersion,
                BudgetDate = budget.BudgetDate,
                StatusCode = budget.StatusCode,
                StatusName = GetName(budget.StatusCode, statusMap),
                IsCurrent = budget.IsCurrent,
                IsOfficial = IsOfficialStatus(budget.StatusCode),
                IsLocked = IsLockedStatus(budget.StatusCode),
                CanEdit = CanEditBudget(budget.StatusCode),
                ContractAmountSnapshot = contractAmount,
                Description = budget.Description,
                TotalCost = totalCost,
                AccumulatedCost = accumulated,
                RemainingAmount = remaining,
                VarianceAmount = variance,
                BudgetGrossProfit = grossProfit,
                BudgetGrossMarginRate = contractAmount == 0m ? 0m : Math.Round(grossProfit / contractAmount * 100m, 2),
                ItemCount = items.Count,
                CategorySummaries = summaries,
                Items = items.Select(x => ToItemListItem(x, parentMap, categoryMap, approvalMap)).ToList()
            };
        }

        public async Task<ProjectBudgetDetailDto?> GetCurrentDetailByProjectIdAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var currentBudgetId = await _db.ProjectBudgets.AsNoTracking()
                .Where(x => x.ProjectId == projectId
                    && x.IsActive
                    && x.DeletedAt == null
                    && x.IsCurrent
                    && (x.StatusCode == StatusApproved || x.StatusCode == StatusLocked))
                .OrderByDescending(x => x.BudgetVersion)
                .ThenByDescending(x => x.BudgetDate)
                .ThenByDescending(x => x.CreatedAt)
                .Select(x => (int?)x.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (!currentBudgetId.HasValue)
            {
                return null;
            }

            return await GetDetailAsync(currentBudgetId.Value, cancellationToken);
        }

        public async Task<ProjectBudgetEditDto> GetForCreateAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == projectId, cancellationToken);
            if (project == null)
            {
                throw new KeyNotFoundException("找不到指定的專案資料。");
            }

            var nextVersion = (await _db.ProjectBudgets.AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.DeletedAt == null)
                .Select(x => (int?)x.BudgetVersion)
                .MaxAsync(cancellationToken) ?? 0) + 1;

            var amountSummary = await _amountSummaryService.GetSummaryAsync(projectId, cancellationToken);

            return new ProjectBudgetEditDto
            {
                ProjectId = project.Id,
                ProjectNo = project.ProjectNo,
                ProjectNameCN = project.ProjectNameCN,
                BudgetNo = $"BUD-{project.ProjectNo}-{nextVersion:000}",
                BudgetName = $"{project.ProjectNo} {project.ProjectNameCN} 專案預算 v{nextVersion}",
                BudgetVersion = nextVersion,
                BudgetDate = DateTime.Today,
                StatusCode = "DRAFT",
                IsCurrent = false,
                ContractAmountSnapshot = amountSummary.RevenueContractAmount
            };
        }

        public async Task<ProjectBudgetEditDto?> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var row = await _db.ProjectBudgets.AsNoTracking()
                .Join(_db.Projects.AsNoTracking(), b => b.ProjectId, p => p.Id, (b, p) => new { b, p })
                .FirstOrDefaultAsync(x => x.b.Id == id && x.b.IsActive && x.b.DeletedAt == null, cancellationToken);

            if (row == null)
            {
                return null;
            }

            return new ProjectBudgetEditDto
            {
                Id = row.b.Id,
                ProjectId = row.b.ProjectId,
                ProjectNo = row.p.ProjectNo,
                ProjectNameCN = row.p.ProjectNameCN,
                BudgetNo = row.b.BudgetNo,
                BudgetName = row.b.BudgetName,
                BudgetVersion = row.b.BudgetVersion,
                BudgetDate = row.b.BudgetDate,
                StatusCode = row.b.StatusCode,
                IsCurrent = row.b.IsCurrent,
                IsLocked = IsLockedStatus(row.b.StatusCode),
                CanEdit = CanEditBudget(row.b.StatusCode),
                ContractAmountSnapshot = row.b.ContractAmountSnapshot,
                Description = row.b.Description
            };
        }

        public async Task<int> CreateAsync(ProjectBudgetEditDto input, string? userId, CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == input.ProjectId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案資料。");

            var normalizedStatus = NormalizeCode(input.StatusCode, StatusDraft);
            var isCurrent = input.IsCurrent && IsOfficialStatus(normalizedStatus);
            var amountSummary = await _amountSummaryService.GetSummaryAsync(input.ProjectId, cancellationToken);
            if (isCurrent)
            {
                await ClearCurrentBudgetsAsync(input.ProjectId, userId, cancellationToken);
            }

            var budget = new ProjectBudget
            {
                ProjectId = input.ProjectId,
                BudgetNo = Normalize(input.BudgetNo, 50) ?? throw new InvalidOperationException("請輸入預算編號。"),
                BudgetName = Normalize(input.BudgetName, 200) ?? throw new InvalidOperationException("請輸入預算名稱。"),
                BudgetVersion = input.BudgetVersion <= 0 ? 1 : input.BudgetVersion,
                BudgetDate = input.BudgetDate,
                StatusCode = normalizedStatus,
                IsCurrent = isCurrent,
                ContractAmountSnapshot = amountSummary.RevenueContractAmount,
                Description = Normalize(input.Description, 1000),
                IsActive = true,
                CreatedById = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.ProjectBudgets.Add(budget);
            await _db.SaveChangesAsync(cancellationToken);
            return budget.Id;
        }

        public async Task UpdateAsync(ProjectBudgetEditDto input, string? userId, CancellationToken cancellationToken = default)
        {
            var budget = await _db.ProjectBudgets.FirstOrDefaultAsync(x => x.Id == input.Id && x.ProjectId == input.ProjectId && x.IsActive && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案預算。");

            EnsureBudgetEditable(budget);

            var normalizedStatus = NormalizeCode(input.StatusCode, budget.StatusCode);
            var isCurrent = input.IsCurrent && IsOfficialStatus(normalizedStatus);
            if (isCurrent && !budget.IsCurrent)
            {
                await ClearCurrentBudgetsAsync(input.ProjectId, userId, cancellationToken);
            }

            budget.BudgetNo = Normalize(input.BudgetNo, 50) ?? throw new InvalidOperationException("請輸入預算編號。");
            budget.BudgetName = Normalize(input.BudgetName, 200) ?? throw new InvalidOperationException("請輸入預算名稱。");
            budget.BudgetVersion = input.BudgetVersion <= 0 ? 1 : input.BudgetVersion;
            budget.BudgetDate = input.BudgetDate;
            budget.StatusCode = normalizedStatus;
            budget.IsCurrent = isCurrent;
            // 合約金額快照屬於預算版本歷史資料；建立時寫入，後續編輯預算基本資料時不再依即時統計或表單欄位改寫。
            budget.Description = Normalize(input.Description, 1000);
            budget.UpdatedById = userId;
            budget.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(int id, string? userId, CancellationToken cancellationToken = default)
        {
            var budget = await _db.ProjectBudgets.FirstOrDefaultAsync(x => x.Id == id && x.IsActive && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案預算。");

            if (IsLockedStatus(budget.StatusCode))
            {
                throw new InvalidOperationException("已鎖定的預算不可刪除，請複製新版後再調整。");
            }

            var items = await _db.ProjectBudgetItems.Where(x => x.ProjectBudgetId == id && x.IsActive && x.DeletedAt == null).ToListAsync(cancellationToken);
            foreach (var item in items)
            {
                item.IsActive = false;
                item.DeletedById = userId;
                item.DeletedAt = DateTime.UtcNow;
                item.UpdatedById = userId;
                item.UpdatedAt = DateTime.UtcNow;
            }

            budget.IsActive = false;
            budget.IsCurrent = false;
            budget.DeletedById = userId;
            budget.DeletedAt = DateTime.UtcNow;
            budget.UpdatedById = userId;
            budget.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task SubmitAsync(int id, string? userId, CancellationToken cancellationToken = default)
        {
            var budget = await GetBudgetForWorkflowAsync(id, cancellationToken);
            if (!string.Equals(budget.StatusCode, StatusDraft, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("只有草稿預算可以送審。");
            }

            budget.StatusCode = StatusSubmitted;
            budget.IsCurrent = false;
            Touch(budget, userId);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task ApproveAsync(int id, string? userId, CancellationToken cancellationToken = default)
        {
            var budget = await GetBudgetForWorkflowAsync(id, cancellationToken);
            if (!string.Equals(budget.StatusCode, StatusSubmitted, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("只有已送審預算可以核准。");
            }

            budget.StatusCode = StatusApproved;
            Touch(budget, userId);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task LockAsync(int id, string? userId, CancellationToken cancellationToken = default)
        {
            var budget = await GetBudgetForWorkflowAsync(id, cancellationToken);
            if (!string.Equals(budget.StatusCode, StatusApproved, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("只有已核准預算可以鎖定。");
            }

            budget.StatusCode = StatusLocked;
            Touch(budget, userId);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task CancelAsync(int id, string? userId, CancellationToken cancellationToken = default)
        {
            var budget = await GetBudgetForWorkflowAsync(id, cancellationToken);
            if (string.Equals(budget.StatusCode, StatusLocked, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("已鎖定預算不可取消，請複製新版後調整。");
            }

            if (string.Equals(budget.StatusCode, StatusCancelled, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("此預算已取消。");
            }

            budget.StatusCode = StatusCancelled;
            budget.IsCurrent = false;
            Touch(budget, userId);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task SetCurrentAsync(int id, string? userId, CancellationToken cancellationToken = default)
        {
            var budget = await GetBudgetForWorkflowAsync(id, cancellationToken);
            if (!IsOfficialStatus(budget.StatusCode))
            {
                throw new InvalidOperationException("只有已核准或已鎖定的預算可以設定為目前版本。");
            }

            await ClearCurrentBudgetsAsync(budget.ProjectId, userId, cancellationToken);
            budget.IsCurrent = true;
            Touch(budget, userId);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task<int> CloneAsync(int id, string? userId, CancellationToken cancellationToken = default)
        {
            var source = await _db.ProjectBudgets.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案預算。");

            var nextVersion = (await _db.ProjectBudgets.AsNoTracking()
                .Where(x => x.ProjectId == source.ProjectId && x.DeletedAt == null)
                .Select(x => (int?)x.BudgetVersion)
                .MaxAsync(cancellationToken) ?? 0) + 1;

            var sourceItems = await _db.ProjectBudgetItems.AsNoTracking()
                .Where(x => x.ProjectBudgetId == source.Id && x.IsActive && x.DeletedAt == null)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);

            var newBudgetNo = BuildNextBudgetNo(source.BudgetNo, nextVersion);
            var newBudget = new ProjectBudget
            {
                ProjectId = source.ProjectId,
                BudgetNo = newBudgetNo,
                BudgetName = BuildNextBudgetName(source.BudgetName, nextVersion),
                BudgetVersion = nextVersion,
                BudgetDate = DateTime.Today,
                StatusCode = StatusDraft,
                IsCurrent = false,
                ContractAmountSnapshot = source.ContractAmountSnapshot,
                Description = source.Description,
                IsActive = true,
                CreatedById = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.ProjectBudgets.Add(newBudget);
            await _db.SaveChangesAsync(cancellationToken);

            foreach (var sourceItem in sourceItems)
            {
                _db.ProjectBudgetItems.Add(new ProjectBudgetItem
                {
                    ProjectBudgetId = newBudget.Id,
                    ParentCategoryCode = sourceItem.ParentCategoryCode,
                    CategoryCode = sourceItem.CategoryCode,
                    ItemCode = sourceItem.ItemCode,
                    ItemName = sourceItem.ItemName,
                    VendorName = sourceItem.VendorName,
                    BrandName = sourceItem.BrandName,
                    Description = sourceItem.Description,
                    Unit = sourceItem.Unit,
                    Quantity = sourceItem.Quantity,
                    UnitPrice = sourceItem.UnitPrice,
                    TotalCost = sourceItem.TotalCost,
                    AccumulatedCost = sourceItem.AccumulatedCost,
                    RemainingAmount = sourceItem.RemainingAmount,
                    VarianceAmount = sourceItem.VarianceAmount,
                    CompletionRate = sourceItem.CompletionRate,
                    ApprovalStatusCode = sourceItem.ApprovalStatusCode,
                    SortOrder = sourceItem.SortOrder,
                    Remark = sourceItem.Remark,
                    IsActive = true,
                    CreatedById = userId,
                    CreatedAt = DateTime.UtcNow
                });
            }

            await _db.SaveChangesAsync(cancellationToken);
            return newBudget.Id;
        }

        public async Task<ProjectBudgetItemEditDto> GetItemForCreateAsync(int projectBudgetId, string? categoryCode = null, CancellationToken cancellationToken = default)
        {
            var row = await GetBudgetProjectRowAsync(projectBudgetId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案預算。");

            var maxSort = await _db.ProjectBudgetItems.AsNoTracking()
                .Where(x => x.ProjectBudgetId == projectBudgetId && x.IsActive && x.DeletedAt == null)
                .Select(x => (int?)x.SortOrder)
                .MaxAsync(cancellationToken) ?? 0;

            var category = NormalizeCode(categoryCode, "DOMESTIC_PURCHASE");
            var parent = GetParentCategoryByCategory(category);

            return new ProjectBudgetItemEditDto
            {
                ProjectBudgetId = row.Budget.Id,
                ProjectId = row.Project.Id,
                ProjectNo = row.Project.ProjectNo,
                ProjectNameCN = row.Project.ProjectNameCN,
                BudgetNo = row.Budget.BudgetNo,
                BudgetName = row.Budget.BudgetName,
                IsBudgetLocked = IsLockedStatus(row.Budget.StatusCode),
                ParentCategoryCode = parent,
                CategoryCode = category,
                ApprovalStatusCode = "UNAPPROVED",
                SortOrder = maxSort + 10
            };
        }

        public async Task<ProjectBudgetItemEditDto?> GetItemForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var row = await _db.ProjectBudgetItems.AsNoTracking()
                .Join(_db.ProjectBudgets.AsNoTracking(), item => item.ProjectBudgetId, budget => budget.Id, (item, budget) => new { item, budget })
                .Join(_db.Projects.AsNoTracking(), row => row.budget.ProjectId, project => project.Id, (row, project) => new { row.item, row.budget, project })
                .FirstOrDefaultAsync(x => x.item.Id == id && x.item.IsActive && x.item.DeletedAt == null && x.budget.IsActive && x.budget.DeletedAt == null, cancellationToken);

            if (row == null)
            {
                return null;
            }

            return new ProjectBudgetItemEditDto
            {
                Id = row.item.Id,
                ProjectBudgetId = row.item.ProjectBudgetId,
                ProjectId = row.project.Id,
                ProjectNo = row.project.ProjectNo,
                ProjectNameCN = row.project.ProjectNameCN,
                BudgetNo = row.budget.BudgetNo,
                BudgetName = row.budget.BudgetName,
                IsBudgetLocked = IsLockedStatus(row.budget.StatusCode),
                ParentCategoryCode = row.item.ParentCategoryCode,
                CategoryCode = row.item.CategoryCode,
                ItemCode = row.item.ItemCode,
                ItemName = row.item.ItemName,
                VendorName = row.item.VendorName,
                BrandName = row.item.BrandName,
                Description = row.item.Description,
                Unit = row.item.Unit,
                Quantity = row.item.Quantity,
                UnitPrice = row.item.UnitPrice,
                TotalCost = row.item.TotalCost,
                AccumulatedCost = row.item.AccumulatedCost,
                RemainingAmount = row.item.RemainingAmount,
                VarianceAmount = row.item.VarianceAmount,
                CompletionRate = row.item.CompletionRate,
                ApprovalStatusCode = row.item.ApprovalStatusCode,
                SortOrder = row.item.SortOrder,
                Remark = row.item.Remark
            };
        }

        public async Task<int> CreateItemAsync(ProjectBudgetItemEditDto input, string? userId, CancellationToken cancellationToken = default)
        {
            var budget = await _db.ProjectBudgets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == input.ProjectBudgetId && x.IsActive && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案預算。");

            EnsureBudgetEditable(budget);

            NormalizeItemValues(input);

            var item = new ProjectBudgetItem
            {
                ProjectBudgetId = budget.Id,
                ParentCategoryCode = NormalizeCode(input.ParentCategoryCode, GetParentCategoryByCategory(input.CategoryCode)),
                CategoryCode = NormalizeCode(input.CategoryCode, "DOMESTIC_PURCHASE"),
                ItemCode = Normalize(input.ItemCode, 50),
                ItemName = Normalize(input.ItemName, 200) ?? throw new InvalidOperationException("請輸入項目名稱。"),
                VendorName = Normalize(input.VendorName, 200),
                BrandName = Normalize(input.BrandName, 200),
                Description = Normalize(input.Description, 1000),
                Unit = Normalize(input.Unit, 50),
                Quantity = input.Quantity,
                UnitPrice = input.UnitPrice,
                TotalCost = input.TotalCost,
                AccumulatedCost = input.AccumulatedCost,
                RemainingAmount = input.RemainingAmount,
                VarianceAmount = input.VarianceAmount,
                CompletionRate = input.CompletionRate,
                ApprovalStatusCode = NormalizeCode(input.ApprovalStatusCode, "UNAPPROVED"),
                SortOrder = input.SortOrder,
                Remark = Normalize(input.Remark, 1000),
                IsActive = true,
                CreatedById = userId,
                CreatedAt = DateTime.UtcNow
            };

            _db.ProjectBudgetItems.Add(item);
            await _db.SaveChangesAsync(cancellationToken);
            return item.Id;
        }

        public async Task UpdateItemAsync(ProjectBudgetItemEditDto input, string? userId, CancellationToken cancellationToken = default)
        {
            var item = await _db.ProjectBudgetItems.FirstOrDefaultAsync(x => x.Id == input.Id && x.ProjectBudgetId == input.ProjectBudgetId && x.IsActive && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的預算項目。");
            var budget = await _db.ProjectBudgets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == input.ProjectBudgetId && x.IsActive && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案預算。");

            EnsureBudgetEditable(budget);

            NormalizeItemValues(input);

            item.ParentCategoryCode = NormalizeCode(input.ParentCategoryCode, GetParentCategoryByCategory(input.CategoryCode));
            item.CategoryCode = NormalizeCode(input.CategoryCode, "DOMESTIC_PURCHASE");
            item.ItemCode = Normalize(input.ItemCode, 50);
            item.ItemName = Normalize(input.ItemName, 200) ?? throw new InvalidOperationException("請輸入項目名稱。");
            item.VendorName = Normalize(input.VendorName, 200);
            item.BrandName = Normalize(input.BrandName, 200);
            item.Description = Normalize(input.Description, 1000);
            item.Unit = Normalize(input.Unit, 50);
            item.Quantity = input.Quantity;
            item.UnitPrice = input.UnitPrice;
            item.TotalCost = input.TotalCost;
            item.AccumulatedCost = input.AccumulatedCost;
            item.RemainingAmount = input.RemainingAmount;
            item.VarianceAmount = input.VarianceAmount;
            item.CompletionRate = input.CompletionRate;
            item.ApprovalStatusCode = NormalizeCode(input.ApprovalStatusCode, "UNAPPROVED");
            item.SortOrder = input.SortOrder;
            item.Remark = Normalize(input.Remark, 1000);
            item.UpdatedById = userId;
            item.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteItemAsync(int id, string? userId, CancellationToken cancellationToken = default)
        {
            var item = await _db.ProjectBudgetItems.FirstOrDefaultAsync(x => x.Id == id && x.IsActive && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的預算項目。");
            var budget = await _db.ProjectBudgets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == item.ProjectBudgetId && x.IsActive && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案預算。");

            EnsureBudgetEditable(budget);

            item.IsActive = false;
            item.DeletedById = userId;
            item.DeletedAt = DateTime.UtcNow;
            item.UpdatedById = userId;
            item.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        public Task<IReadOnlyList<LookupOptionDto>> GetStatusOptionsAsync(CancellationToken cancellationToken = default) => GetCodeOptionsAsync(BudgetStatusCodeType, GetDefaultStatusOptions(), cancellationToken);
        public Task<IReadOnlyList<LookupOptionDto>> GetParentCategoryOptionsAsync(CancellationToken cancellationToken = default) => GetCodeOptionsAsync(ParentCategoryCodeType, GetDefaultParentCategoryOptions(), cancellationToken);
        public Task<IReadOnlyList<LookupOptionDto>> GetCategoryOptionsAsync(CancellationToken cancellationToken = default) => GetCodeOptionsAsync(CategoryCodeType, GetDefaultCategoryOptions(), cancellationToken);
        public Task<IReadOnlyList<LookupOptionDto>> GetApprovalStatusOptionsAsync(CancellationToken cancellationToken = default) => GetCodeOptionsAsync(ApprovalStatusCodeType, GetDefaultApprovalStatusOptions(), cancellationToken);

        private async Task<IReadOnlyList<LookupOptionDto>> GetCodeOptionsAsync(string codeType, IReadOnlyList<LookupOptionDto> fallback, CancellationToken cancellationToken)
        {
            var rows = await _db.CommonCodes.AsNoTracking()
                .Where(x => x.CodeType == codeType && x.IsActive)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Code)
                .Select(x => new LookupOptionDto { Id = (int)x.Id, Code = x.Code, Name = x.Name })
                .ToListAsync(cancellationToken);

            return rows.Count > 0 ? rows : fallback;
        }

        private async Task<Dictionary<string, string>> GetNameMapAsync(string codeType, CancellationToken cancellationToken)
        {
            IReadOnlyList<LookupOptionDto> fallback;
            if (string.Equals(codeType, BudgetStatusCodeType, StringComparison.OrdinalIgnoreCase))
            {
                fallback = GetDefaultStatusOptions();
            }
            else if (string.Equals(codeType, ParentCategoryCodeType, StringComparison.OrdinalIgnoreCase))
            {
                fallback = GetDefaultParentCategoryOptions();
            }
            else if (string.Equals(codeType, CategoryCodeType, StringComparison.OrdinalIgnoreCase))
            {
                fallback = GetDefaultCategoryOptions();
            }
            else if (string.Equals(codeType, ApprovalStatusCodeType, StringComparison.OrdinalIgnoreCase))
            {
                fallback = GetDefaultApprovalStatusOptions();
            }
            else
            {
                fallback = new List<LookupOptionDto>();
            }

            var rows = await GetCodeOptionsAsync(codeType, fallback, cancellationToken);

            return rows.GroupBy(x => x.Code, StringComparer.OrdinalIgnoreCase).ToDictionary(x => x.Key, x => x.First().Name, StringComparer.OrdinalIgnoreCase);
        }

        private async Task<ProjectBudget> GetBudgetForWorkflowAsync(int id, CancellationToken cancellationToken)
        {
            return await _db.ProjectBudgets.FirstOrDefaultAsync(x => x.Id == id && x.IsActive && x.DeletedAt == null, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案預算。");
        }

        private static bool IsOfficialStatus(string? statusCode)
        {
            return string.Equals(statusCode, StatusApproved, StringComparison.OrdinalIgnoreCase)
                || string.Equals(statusCode, StatusLocked, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsLockedStatus(string? statusCode)
        {
            return string.Equals(statusCode, StatusLocked, StringComparison.OrdinalIgnoreCase);
        }

        private static bool CanEditBudget(string? statusCode)
        {
            return !string.Equals(statusCode, StatusLocked, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(statusCode, StatusCancelled, StringComparison.OrdinalIgnoreCase);
        }

        private static void EnsureBudgetEditable(ProjectBudget budget)
        {
            if (!CanEditBudget(budget.StatusCode))
            {
                throw new InvalidOperationException("此預算已鎖定或取消，不可編輯；請複製新版後再調整。");
            }
        }

        private static void Touch(ProjectBudget budget, string? userId)
        {
            budget.UpdatedById = userId;
            budget.UpdatedAt = DateTime.UtcNow;
        }

        private static string BuildNextBudgetNo(string sourceBudgetNo, int nextVersion)
        {
            var text = Normalize(sourceBudgetNo, 50) ?? $"BUD-{nextVersion:000}";
            var lastDash = text.LastIndexOf('-');
            if (lastDash >= 0 && lastDash < text.Length - 1)
            {
                var prefix = text[..(lastDash + 1)];
                var candidate = $"{prefix}{nextVersion:000}";
                return candidate.Length <= 50 ? candidate : candidate[^50..];
            }

            var fallback = $"{text}-{nextVersion:000}";
            return fallback.Length <= 50 ? fallback : fallback[^50..];
        }

        private static string BuildNextBudgetName(string sourceBudgetName, int nextVersion)
        {
            var baseName = Normalize(sourceBudgetName, 180) ?? "專案預算";
            var marker = " v";
            var index = baseName.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (index > 0 && index + marker.Length < baseName.Length && int.TryParse(baseName[(index + marker.Length)..], out _))
            {
                baseName = baseName[..index];
            }

            var name = $"{baseName} v{nextVersion}";
            return name.Length <= 200 ? name : name[..200];
        }

        private async Task ClearCurrentBudgetsAsync(int projectId, string? userId, CancellationToken cancellationToken)
        {
            var rows = await _db.ProjectBudgets.Where(x => x.ProjectId == projectId && x.IsCurrent && x.IsActive && x.DeletedAt == null).ToListAsync(cancellationToken);
            foreach (var row in rows)
            {
                row.IsCurrent = false;
                row.UpdatedById = userId;
                row.UpdatedAt = DateTime.UtcNow;
            }
        }

        private async Task<BudgetProjectRow?> GetBudgetProjectRowAsync(int budgetId, CancellationToken cancellationToken)
        {
            var row = await _db.ProjectBudgets.AsNoTracking()
                .Join(_db.Projects.AsNoTracking(), b => b.ProjectId, p => p.Id, (b, p) => new { Budget = b, Project = p })
                .FirstOrDefaultAsync(x => x.Budget.Id == budgetId && x.Budget.IsActive && x.Budget.DeletedAt == null, cancellationToken);

            return row == null ? null : new BudgetProjectRow(row.Budget, row.Project);
        }

        private static ProjectBudgetListItemDto ToListItem(ProjectBudget budget, GTec.Domain.Entities.Project project, IReadOnlyList<ProjectBudgetItem> items, IReadOnlyDictionary<string, string> statusMap)
        {
            var contractAmount = budget.ContractAmountSnapshot ?? 0m;
            var totalCost = items.Sum(x => x.TotalCost);
            var accumulated = items.Sum(x => x.AccumulatedCost);
            var remaining = items.Sum(CalcRemainingAmount);
            var variance = items.Sum(CalcVarianceAmount);
            var grossProfit = contractAmount - totalCost;

            return new ProjectBudgetListItemDto
            {
                Id = budget.Id,
                ProjectId = project.Id,
                ProjectNo = project.ProjectNo,
                ProjectNameCN = project.ProjectNameCN,
                BudgetNo = budget.BudgetNo,
                BudgetName = budget.BudgetName,
                BudgetVersion = budget.BudgetVersion,
                BudgetDate = budget.BudgetDate,
                StatusCode = budget.StatusCode,
                StatusName = GetName(budget.StatusCode, statusMap),
                IsCurrent = budget.IsCurrent,
                IsOfficial = IsOfficialStatus(budget.StatusCode),
                IsLocked = IsLockedStatus(budget.StatusCode),
                CanEdit = CanEditBudget(budget.StatusCode),
                ContractAmountSnapshot = contractAmount,
                TotalCost = totalCost,
                AccumulatedCost = accumulated,
                RemainingAmount = remaining,
                VarianceAmount = variance,
                BudgetGrossProfit = grossProfit,
                BudgetGrossMarginRate = contractAmount == 0m ? 0m : Math.Round(grossProfit / contractAmount * 100m, 2),
                ItemCount = items.Count,
                IsActive = budget.IsActive,
                CreatedAt = budget.CreatedAt,
                UpdatedAt = budget.UpdatedAt
            };
        }

        private static ProjectBudgetItemListItemDto ToItemListItem(ProjectBudgetItem item, IReadOnlyDictionary<string, string> parentMap, IReadOnlyDictionary<string, string> categoryMap, IReadOnlyDictionary<string, string> approvalMap)
        {
            return new ProjectBudgetItemListItemDto
            {
                Id = item.Id,
                ProjectBudgetId = item.ProjectBudgetId,
                ParentCategoryCode = item.ParentCategoryCode,
                ParentCategoryName = GetName(item.ParentCategoryCode, parentMap),
                CategoryCode = item.CategoryCode,
                CategoryName = GetName(item.CategoryCode, categoryMap),
                ItemCode = item.ItemCode,
                ItemName = item.ItemName,
                VendorName = item.VendorName,
                BrandName = item.BrandName,
                Description = item.Description,
                Unit = item.Unit,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                TotalCost = item.TotalCost,
                AccumulatedCost = item.AccumulatedCost,
                RemainingAmount = CalcRemainingAmount(item),
                VarianceAmount = CalcVarianceAmount(item),
                CompletionRate = item.CompletionRate ?? (item.TotalCost == 0m ? 0m : Math.Round(item.AccumulatedCost / item.TotalCost * 100m, 2)),
                ApprovalStatusCode = item.ApprovalStatusCode,
                ApprovalStatusName = GetName(item.ApprovalStatusCode, approvalMap),
                SortOrder = item.SortOrder,
                Remark = item.Remark,
                IsActive = item.IsActive,
                CreatedAt = item.CreatedAt,
                UpdatedAt = item.UpdatedAt
            };
        }

        private static void NormalizeItemValues(ProjectBudgetItemEditDto input)
        {
            input.CategoryCode = NormalizeCode(input.CategoryCode, "DOMESTIC_PURCHASE");
            input.ParentCategoryCode = NormalizeCode(input.ParentCategoryCode, GetParentCategoryByCategory(input.CategoryCode));

            if (input.TotalCost <= 0m && input.Quantity.HasValue && input.UnitPrice.HasValue)
            {
                input.TotalCost = Math.Round(input.Quantity.Value * input.UnitPrice.Value, 2);
            }

            input.RemainingAmount ??= Math.Max(0m, input.TotalCost - input.AccumulatedCost);
            input.VarianceAmount = input.AccumulatedCost + (input.RemainingAmount ?? 0m) - input.TotalCost;
            input.CompletionRate = input.TotalCost == 0m ? 0m : Math.Round(input.AccumulatedCost / input.TotalCost * 100m, 2);
        }

        private static decimal CalcRemainingAmount(ProjectBudgetItem item) => item.RemainingAmount ?? Math.Max(0m, item.TotalCost - item.AccumulatedCost);
        private static decimal CalcVarianceAmount(ProjectBudgetItem item) => item.VarianceAmount ?? (item.AccumulatedCost + CalcRemainingAmount(item) - item.TotalCost);

        private static string GetParentCategoryByCategory(string? categoryCode)
        {
            return NormalizeCode(categoryCode, "DOMESTIC_PURCHASE") switch
            {
                "FOREIGN_PURCHASE" => "MATERIAL_EQUIPMENT",
                "DOMESTIC_PURCHASE" => "MATERIAL_EQUIPMENT",
                "PROJECT_LABOR" => "LABOR",
                "SUBCONTRACT" => "SUBCONTRACT",
                "OTHER" => "ADMIN",
                "TRAVEL" => "ADMIN",
                _ => "MATERIAL_EQUIPMENT"
            };
        }

        private static int GetCategorySort(string code)
        {
            return code switch
            {
                "MATERIAL_EQUIPMENT" => 10,
                "FOREIGN_PURCHASE" => 11,
                "DOMESTIC_PURCHASE" => 12,
                "LABOR" => 20,
                "PROJECT_LABOR" => 21,
                "SUBCONTRACT" => 30,
                "ADMIN" => 40,
                "OTHER" => 41,
                "TRAVEL" => 42,
                _ => 999
            };
        }

        private static string GetName(string code, IReadOnlyDictionary<string, string> map)
        {
            if (map.TryGetValue(code, out var name) && !string.IsNullOrWhiteSpace(name))
            {
                return name;
            }

            return code switch
            {
                "DRAFT" => "草稿",
                "SUBMITTED" => "已送審",
                "APPROVED" => "已核准",
                "LOCKED" => "已鎖定",
                "CANCELLED" => "已取消",
                "MATERIAL_EQUIPMENT" => "材料設備",
                "LABOR" => "人力費用",
                "SUBCONTRACT" => "發包工程",
                "ADMIN" => "行政費用",
                "FOREIGN_PURCHASE" => "國外採購",
                "DOMESTIC_PURCHASE" => "國內採購",
                "PROJECT_LABOR" => "專案人員費用",
                "OTHER" => "其他費用",
                "TRAVEL" => "交通住宿費用",
                "APPROVED_ITEM" => "已核准",
                "UNAPPROVED" => "未核准",
                _ => code
            };
        }

        private static IReadOnlyList<LookupOptionDto> GetDefaultStatusOptions() => new List<LookupOptionDto>
        {
            new() { Id = 1, Code = "DRAFT", Name = "草稿" },
            new() { Id = 2, Code = "SUBMITTED", Name = "已送審" },
            new() { Id = 3, Code = "APPROVED", Name = "已核准" },
            new() { Id = 4, Code = "LOCKED", Name = "已鎖定" },
            new() { Id = 5, Code = "CANCELLED", Name = "已取消" }
        };

        private static IReadOnlyList<LookupOptionDto> GetDefaultParentCategoryOptions() => new List<LookupOptionDto>
        {
            new() { Id = 1, Code = "MATERIAL_EQUIPMENT", Name = "材料設備" },
            new() { Id = 2, Code = "LABOR", Name = "人力費用" },
            new() { Id = 3, Code = "SUBCONTRACT", Name = "發包工程" },
            new() { Id = 4, Code = "ADMIN", Name = "行政費用" }
        };

        private static IReadOnlyList<LookupOptionDto> GetDefaultCategoryOptions() => new List<LookupOptionDto>
        {
            new() { Id = 1, Code = "FOREIGN_PURCHASE", Name = "國外採購" },
            new() { Id = 2, Code = "DOMESTIC_PURCHASE", Name = "國內採購" },
            new() { Id = 3, Code = "PROJECT_LABOR", Name = "專案人員費用" },
            new() { Id = 4, Code = "SUBCONTRACT", Name = "發包工程" },
            new() { Id = 5, Code = "OTHER", Name = "其他費用" },
            new() { Id = 6, Code = "TRAVEL", Name = "交通住宿費用" }
        };

        private static IReadOnlyList<LookupOptionDto> GetDefaultApprovalStatusOptions() => new List<LookupOptionDto>
        {
            new() { Id = 1, Code = "APPROVED_ITEM", Name = "已核准" },
            new() { Id = 2, Code = "UNAPPROVED", Name = "未核准" }
        };

        private static string NormalizeCode(string? value, string fallback)
        {
            var code = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim().ToUpperInvariant();
            return code.Length <= 50 ? code : code[..50];
        }

        private static string? Normalize(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var text = value.Trim();
            return text.Length <= maxLength ? text : text[..maxLength];
        }

        private static ProjectDto ToProjectDto(GTec.Domain.Entities.Project project)
        {
            return new ProjectDto
            {
                Id = project.Id,
                ProjectNo = project.ProjectNo,
                ProjectNameCN = project.ProjectNameCN,
                ProjectNameEN = project.ProjectNameEN,
                ProjectDescription = project.ProjectDescription,
                CoverProjectPhotoId = project.CoverProjectPhotoId,
                StartDate = project.StartDate,
                EndDate = project.EndDate,
                ContractAmountLocal = null,
                ContractAmountOrig = null,
                GrossMarginRate = project.GrossMarginRate,
                ProgressPercent = project.ProgressPercent,
                Year = project.Year,
                IsActive = project.IsActive
            };
        }

        private sealed record BudgetProjectRow(ProjectBudget Budget, GTec.Domain.Entities.Project Project);
    }
}
