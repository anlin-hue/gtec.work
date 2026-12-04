using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Domain.Entities;
using ProjectEntity = GTec.Domain.Entities.Project;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectWorkflowFormService : IProjectWorkflowFormService
    {
        private readonly ApplicationDbContext _db;
        private readonly IProjectService _projectService;

        public ProjectWorkflowFormService(ApplicationDbContext db, IProjectService projectService)
        {
            _db = db;
            _projectService = projectService;
        }

        public async Task<ProjectWorkflowFormIndexDto> GetIndexAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var project = await _projectService.GetByIdAsync(projectId, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案資料。");

            var forms = await _db.ProjectWorkflowForms.AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.IsActive)
                .OrderBy(x => x.FormTypeCode)
                .ThenByDescending(x => x.VersionNo)
                .ToListAsync(cancellationToken);

            return new ProjectWorkflowFormIndexDto
            {
                ProjectId = projectId,
                Project = project,
                Forms = forms.Select(ToListDto).ToList()
            };
        }

        public async Task<ProjectWorkflowFormManagementIndexDto> GetManagementIndexAsync(string formTypeCode, CancellationToken cancellationToken = default)
        {
            var normalized = (formTypeCode ?? string.Empty).Trim().ToUpperInvariant();
            var isFinal = normalized == "BID_FINAL";
            if (!isFinal) normalized = NormalizeType(normalized);

            var query = _db.ProjectWorkflowForms.AsNoTracking()
                .Where(x => x.IsActive && x.Project != null && x.Project.IsActive);

            if (isFinal)
            {
                query = query.Where(x => x.FormTypeCode == ProjectWorkflowFormTypes.BidOpeningReport
                    || x.FormTypeCode == ProjectWorkflowFormTypes.BidClosingNotice
                    || x.FormTypeCode == ProjectWorkflowFormTypes.BidClosingReport);
            }
            else
            {
                query = query.Where(x => x.FormTypeCode == normalized);
            }

            var rows = await query
                .OrderByDescending(x => x.Project!.ProjectNo)
                .ThenByDescending(x => x.VersionNo)
                .Select(x => new ProjectWorkflowFormManagementItemDto
                {
                    Id = x.Id,
                    ProjectId = x.ProjectId,
                    ProjectNo = x.ProjectNoSnapshot ?? x.Project!.ProjectNo,
                    ProjectName = x.ProjectNameSnapshot ?? x.Project!.ProjectNameCN,
                    FormTypeCode = x.FormTypeCode,
                    FormNo = x.FormNo,
                    VersionNo = x.VersionNo,
                    IsCurrent = x.IsCurrent,
                    IsSelectedForBid = x.Project!.SelectedQuotationAuthorizationFormId == x.Id,
                    StatusCode = x.StatusCode,
                    QuotationAmount = x.QuotationAmount ?? x.BidAmount,
                    SignatureGeneratedAt = x.SignatureGeneratedAt,
                    SubmittedAt = x.SubmittedAt,
                    ApprovedAt = x.ApprovedAt,
                    VoidedAt = x.VoidedAt,
                    VersionSource = x.VersionSource
                })
                .ToListAsync(cancellationToken);

            foreach (var row in rows)
            {
                row.FormTypeName = ProjectWorkflowFormTypes.GetName(row.FormTypeCode);
                row.StatusName = ProjectWorkflowFormStatuses.GetName(row.StatusCode);
            }

            var title = isFinal ? "開標報告 / 備標結案通知書" : ProjectWorkflowFormTypes.GetName(normalized);
            var description = normalized switch
            {
                ProjectWorkflowFormTypes.QuotationAuthorization => "跨備標案件管理報價授權單各版本、目前版本與投標採用版本。",
                ProjectWorkflowFormTypes.BidCostAnalysis => "管理各備標案件的工程投標成本分析表；成本分析為選用，不作為投標 Gate。",
                _ when isFinal => "管理已投標案件的開標報告與備標結案通知書。",
                _ => "管理備標流程表單。"
            };

            return new ProjectWorkflowFormManagementIndexDto
            {
                PageTitle = title,
                PageDescription = description,
                FormTypeCode = isFinal ? "BID_FINAL" : normalized,
                IsBidFinalDocuments = isFinal,
                Items = rows
            };
        }

        public async Task<ProjectWorkflowFormEditDto> GetOrCreateAsync(int projectId, string formTypeCode, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            formTypeCode = NormalizeType(formTypeCode);
            var project = await _db.Projects.FirstOrDefaultAsync(x => x.Id == projectId && x.IsActive, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案資料。");

            ValidateFormAvailability(project, formTypeCode);

            var existingQuery = _db.ProjectWorkflowForms.AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.FormTypeCode == formTypeCode && x.IsActive);
            var isVersionedBidForm = formTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization
                || formTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis;
            var existing = isVersionedBidForm
                ? await existingQuery.OrderByDescending(x => x.IsCurrent).ThenByDescending(x => x.VersionNo).FirstOrDefaultAsync(cancellationToken)
                : await existingQuery.OrderByDescending(x => x.VersionNo).FirstOrDefaultAsync(cancellationToken);

            if (existing != null)
            {
                return ToEditDto(existing);
            }

            if (IsBidClosingDocument(formTypeCode))
            {
                var otherFinalDocument = await _db.ProjectWorkflowForms.AsNoTracking()
                    .Where(x => x.ProjectId == projectId && x.IsActive
                        && (x.FormTypeCode == ProjectWorkflowFormTypes.BidOpeningReport
                            || x.FormTypeCode == ProjectWorkflowFormTypes.BidClosingNotice
                            || x.FormTypeCode == ProjectWorkflowFormTypes.BidClosingReport))
                    .OrderByDescending(x => x.VersionNo)
                    .FirstOrDefaultAsync(cancellationToken);
                if (otherFinalDocument != null)
                    throw new InvalidOperationException($"此備標案已建立『{ProjectWorkflowFormTypes.GetName(otherFinalDocument.FormTypeCode)}』，不可再建立另一種備標結案文件。");
            }

            if (formTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis
                && string.Equals(await GetCurrentQuotationAuthorizationStatusAsync(projectId, cancellationToken), ProjectWorkflowFormStatuses.Approved, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("目前報價授權單版本已核准，不可再建立工程投標成本分析表。");
            }

            // 工程投標成本分析表為選用，可在報價授權核准前建立，不作為送簽或投標 Gate。
            if (IsBidClosingDocument(formTypeCode) && NormalizeStage(project.ProjectStageCode) != "SUBMITTED")
            {
                throw new InvalidOperationException("只有已標記投標的備標案可以建立「開標報告」或「備標結案通知書」。");
            }

            return CreateFromProject(project, formTypeCode);
        }

        public async Task<ProjectWorkflowFormEditDto?> GetForEditAsync(int id, CancellationToken cancellationToken = default)
        {
            var entity = await _db.ProjectWorkflowForms.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);
            return entity == null ? null : ToEditDto(entity);
        }

        public async Task<ProjectWorkflowFormDto?> GetCurrentQuotationAuthorizationAsync(int projectId, CancellationToken cancellationToken = default)
        {
            var entity = await _db.ProjectWorkflowForms.AsNoTracking()
                .Where(x => x.ProjectId == projectId && x.FormTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization && x.IsActive)
                .OrderByDescending(x => x.IsCurrent)
                .ThenByDescending(x => x.VersionNo)
                .FirstOrDefaultAsync(cancellationToken);
            return entity == null ? null : ToListDto(entity);
        }

        public async Task<int> CreateQuotationAuthorizationVersionAsync(int projectId, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            var project = await _db.Projects.FirstOrDefaultAsync(x => x.Id == projectId && x.IsActive, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的備標專案。");
            if (NormalizeStage(project.ProjectStageCode) != "BIDDING")
                throw new InvalidOperationException("只有尚未標記已投標的備標案可以建立新版報價授權單。");

            var previous = await _db.ProjectWorkflowForms
                .Where(x => x.ProjectId == projectId && x.FormTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization && x.IsActive)
                .OrderByDescending(x => x.VersionNo)
                .FirstOrDefaultAsync(cancellationToken);
            if (previous == null)
                throw new InvalidOperationException("尚未建立第一版報價授權單，請先建立 V01。");
            if (previous.StatusCode != ProjectWorkflowFormStatuses.Approved)
                throw new InvalidOperationException("只有目前版本完成核准後才能建立下一個報價授權版本；草稿／退回請直接修改原版本，已送簽請先完成簽核。");

            var nextVersion = previous.VersionNo + 1;
            await _db.ProjectWorkflowForms
                .Where(x => x.ProjectId == projectId && x.FormTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization && x.IsActive && x.IsCurrent)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.IsCurrent, false), cancellationToken);

            var now = DateTime.UtcNow;
            var entity = new ProjectWorkflowForm
            {
                ProjectId = projectId,
                FormTypeCode = ProjectWorkflowFormTypes.QuotationAuthorization,
                FormNo = BuildFormNo(project.ProjectNo, ProjectWorkflowFormTypes.QuotationAuthorization, nextVersion),
                VersionNo = nextVersion,
                IsCurrent = true,
                ReferencedQuotationAuthorizationFormId = null,
                StatusCode = ProjectWorkflowFormStatuses.Draft,
                ProjectNoSnapshot = previous.ProjectNoSnapshot,
                ProjectNameSnapshot = previous.ProjectNameSnapshot,
                TenderAgencySnapshot = previous.TenderAgencySnapshot,
                OwnerIdSnapshot = previous.OwnerIdSnapshot,
                OrdererIdSnapshot = previous.OrdererIdSnapshot,
                ProjectManagerIdSnapshot = previous.ProjectManagerIdSnapshot,
                SiteManagerIdSnapshot = previous.SiteManagerIdSnapshot,
                ProjectAssistantIdSnapshot = previous.ProjectAssistantIdSnapshot,
                ProjectEngineerIdSnapshot = previous.ProjectEngineerIdSnapshot,
                BidDate = previous.BidDate,
                BidDueDate = previous.BidDueDate,
                BidOpeningDate = previous.BidOpeningDate,
                BidAmount = previous.BidAmount,
                EstimatedCostAmount = previous.EstimatedCostAmount,
                QuotationAmount = previous.QuotationAmount,
                EstimatedGrossProfitAmount = previous.EstimatedGrossProfitAmount,
                EstimatedGrossMarginRate = previous.EstimatedGrossMarginRate,
                Notes = previous.Notes,
                CreatedAt = now,
                CreatedById = currentEmployeeId,
                IsActive = true
            };
            _db.ProjectWorkflowForms.Add(entity);
            project.QuotationAuthorizationStatusCode = ProjectWorkflowFormStatuses.Draft;
            project.LastModifiedBy = currentEmployeeId;
            project.LastModifiedDate = now;
            AddProjectStatusLog(projectId, previous.StatusCode, ProjectWorkflowFormStatuses.Draft, "CreateQuotationAuthorizationVersion",
                "01 報價授權單", currentEmployeeId, $"建立新版報價授權單 V{nextVersion:00}；上一版 V{previous.VersionNo:00} 保留備查");
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return entity.Id;
        }

        public async Task<int> CreateBidCostAnalysisVersionAsync(int projectId, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            var project = await _db.Projects.FirstOrDefaultAsync(x => x.Id == projectId && x.IsActive, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的備標專案。");
            if (NormalizeStage(project.ProjectStageCode) != "BIDDING")
                throw new InvalidOperationException("只有尚未標記已投標的備標案可以建立新版工程投標成本分析表。");

            var quotationStatus = await GetCurrentQuotationAuthorizationStatusAsync(projectId, cancellationToken);
            if (string.Equals(quotationStatus, ProjectWorkflowFormStatuses.Approved, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("目前報價授權單版本已核准，工程投標成本分析表已鎖定，不可再建立新版。");

            var previous = await _db.ProjectWorkflowForms
                .Where(x => x.ProjectId == projectId && x.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis && x.IsActive)
                .OrderByDescending(x => x.VersionNo)
                .FirstOrDefaultAsync(cancellationToken);
            if (previous == null)
                throw new InvalidOperationException("尚未建立第一版工程投標成本分析表，請先建立 V01。");
            if (previous.StatusCode != ProjectWorkflowFormStatuses.Void)
                throw new InvalidOperationException("只有目前版本已作廢才能建立下一個工程投標成本分析版本；核准版本為終態，不可再新增版本。");

            var nextVersion = previous.VersionNo + 1;
            await _db.ProjectWorkflowForms
                .Where(x => x.ProjectId == projectId && x.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis && x.IsActive && x.IsCurrent)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.IsCurrent, false), cancellationToken);

            var now = DateTime.UtcNow;
            var entity = new ProjectWorkflowForm
            {
                ProjectId = projectId,
                FormTypeCode = ProjectWorkflowFormTypes.BidCostAnalysis,
                FormNo = BuildFormNo(project.ProjectNo, ProjectWorkflowFormTypes.BidCostAnalysis, nextVersion),
                VersionNo = nextVersion,
                IsCurrent = true,
                ReferencedQuotationAuthorizationFormId = previous.ReferencedQuotationAuthorizationFormId,
                StatusCode = ProjectWorkflowFormStatuses.Draft,
                ProjectNoSnapshot = previous.ProjectNoSnapshot,
                ProjectNameSnapshot = previous.ProjectNameSnapshot,
                TenderAgencySnapshot = previous.TenderAgencySnapshot,
                OwnerIdSnapshot = previous.OwnerIdSnapshot,
                OrdererIdSnapshot = previous.OrdererIdSnapshot,
                ProjectManagerIdSnapshot = previous.ProjectManagerIdSnapshot,
                SiteManagerIdSnapshot = previous.SiteManagerIdSnapshot,
                ProjectAssistantIdSnapshot = previous.ProjectAssistantIdSnapshot,
                ProjectEngineerIdSnapshot = previous.ProjectEngineerIdSnapshot,
                BidDate = previous.BidDate,
                BidDueDate = previous.BidDueDate,
                BidOpeningDate = previous.BidOpeningDate,
                BidAmount = previous.BidAmount,
                EstimatedCostAmount = previous.EstimatedCostAmount,
                QuotationAmount = previous.QuotationAmount,
                EstimatedGrossProfitAmount = previous.EstimatedGrossProfitAmount,
                EstimatedGrossMarginRate = previous.EstimatedGrossMarginRate,
                PayloadJson = previous.PayloadJson,
                Notes = previous.Notes,
                PreviousVersionId = previous.Id,
                VersionSource = "COPY",
                CreatedAt = now,
                CreatedById = currentEmployeeId,
                IsActive = true
            };
            _db.ProjectWorkflowForms.Add(entity);
            AddProjectStatusLog(projectId, previous.StatusCode, ProjectWorkflowFormStatuses.Draft, "CreateBidCostAnalysisVersion",
                "02 工程投標成本分析表", currentEmployeeId, $"建立新版工程投標成本分析表 V{nextVersion:00}；上一版 V{previous.VersionNo:00} 保留備查");
            await _db.SaveChangesAsync(cancellationToken);

            // 454：新版分析表保留自己的 BOQ Snapshot 與 Cost↔BOQ Mapping，不覆蓋舊版本。
            var sourceBoq = await _db.ProjectBidBoqItems
                .Where(x => x.ProjectId == projectId && x.IsActive && (x.ProjectWorkflowFormId == previous.Id || x.ProjectWorkflowFormId == null))
                .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);
            if (sourceBoq.Count > 0)
            {
                var clonedByOldId = new Dictionary<long, ProjectBidBoqItem>();
                foreach (var row in sourceBoq)
                {
                    var clone = new ProjectBidBoqItem
                    {
                        ProjectId = projectId, ProjectWorkflowFormId = entity.Id, SortOrder = row.SortOrder, ItemNo = row.ItemNo,
                        RefItemCode = row.RefItemCode, SourceItemKey = row.SourceItemKey, ItemKind = row.ItemKind,
                        PricingType = row.PricingType, StructureType = row.StructureType, HierarchyPath = row.HierarchyPath,
                        Specification = row.Specification, SourceReference = row.SourceReference, ItemName = row.ItemName, Unit = row.Unit,
                        Quantity = row.Quantity, Remark = row.Remark, SourceFile = row.SourceFile, IsActive = true,
                        CreatedAt = now, CreatedById = currentEmployeeId
                    };
                    clonedByOldId[row.Id] = clone;
                    _db.ProjectBidBoqItems.Add(clone);
                }
                await _db.SaveChangesAsync(cancellationToken);

                var previousMappings = (await _db.ProjectBidCostItemBoqItems
                    .Where(x => x.ProjectWorkflowFormId == previous.Id)
                    .OrderBy(x => x.CostItemIndex).ThenBy(x => x.Id)
                    .ToListAsync(cancellationToken))
                    .GroupBy(x => x.BoqItemId)
                    .Select(g => g.First())
                    .ToList();
                foreach (var map in previousMappings)
                {
                    if (!clonedByOldId.TryGetValue(map.BoqItemId, out var clone)) continue;
                    _db.ProjectBidCostItemBoqItems.Add(new ProjectBidCostItemBoqItem
                    {
                        ProjectId = projectId, ProjectWorkflowFormId = entity.Id, CostItemIndex = map.CostItemIndex,
                        BoqItemId = clone.Id, AllocatedQuantity = map.AllocatedQuantity, CreatedAt = now, CreatedById = currentEmployeeId
                    });
                }
                await _db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return entity.Id;
        }

        public async Task<int> CreateBidCostAnalysisAgentDraftAsync(int projectId, decimal? estimatedCostAmount, decimal? quotationAmount, string? notes, IReadOnlyList<ProjectWorkflowCostItemEditDto>? costItems, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.FirstOrDefaultAsync(x => x.Id == projectId && x.IsActive, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的備標專案。");

            ValidateFormAvailability(project, ProjectWorkflowFormTypes.BidCostAnalysis);
            await EnsureBidCostAnalysisMutableAsync(project.Id, ProjectWorkflowFormTypes.BidCostAnalysis, cancellationToken);

            var existing = await _db.ProjectWorkflowForms
                .Where(x => x.ProjectId == projectId && x.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis && x.IsActive)
                .OrderByDescending(x => x.VersionNo)
                .FirstOrDefaultAsync(cancellationToken);
            if (existing != null)
                return existing.Id;

            var now = DateTime.UtcNow;
            var entity = new ProjectWorkflowForm
            {
                ProjectId = project.Id,
                FormTypeCode = ProjectWorkflowFormTypes.BidCostAnalysis,
                FormNo = BuildFormNo(project.ProjectNo, ProjectWorkflowFormTypes.BidCostAnalysis, 1),
                VersionNo = 1,
                IsCurrent = true,
                StatusCode = ProjectWorkflowFormStatuses.Draft,
                ProjectNoSnapshot = project.ProjectNo,
                ProjectNameSnapshot = project.BidName ?? project.ProjectNameCN,
                TenderAgencySnapshot = project.TenderAgency,
                OwnerIdSnapshot = project.OwnerID,
                OrdererIdSnapshot = project.OrdererID,
                ProjectManagerIdSnapshot = project.ProjectManagerID,
                SiteManagerIdSnapshot = project.SiteManagerID,
                ProjectAssistantIdSnapshot = project.ProjectAssistantID,
                ProjectEngineerIdSnapshot = project.ProjectEngineerID,
                BidDate = project.BidDate,
                BidDueDate = project.BidDueDate,
                BidOpeningDate = project.BidOpeningDate,
                BidAmount = project.BidAmount,
                EstimatedCostAmount = estimatedCostAmount.HasValue && estimatedCostAmount.Value > 0 ? estimatedCostAmount : null,
                // 工程投標成本分析表的「招標預算」來源為標案資料；Agent 未另帶值時回退 Project.BidAmount。
                QuotationAmount = quotationAmount.HasValue && quotationAmount.Value > 0
                    ? quotationAmount
                    : (project.BidAmount.HasValue && project.BidAmount.Value > 0 ? project.BidAmount : null),
                AddressSnapshot = project.Address,
                Notes = string.IsNullOrWhiteSpace(notes) ? "AI 初始草稿（需人工確認並補齊成本資料）。" : notes.Trim(),
                PayloadJson = SerializeCostItems(costItems),
                IsActive = true,
                CreatedAt = now,
                CreatedById = currentEmployeeId,
                VersionSource = "AGENT_INITIAL"
            };

            if (entity.QuotationAmount.HasValue && entity.EstimatedCostAmount.HasValue)
            {
                entity.EstimatedGrossProfitAmount = entity.QuotationAmount.Value - entity.EstimatedCostAmount.Value;
                entity.EstimatedGrossMarginRate = entity.QuotationAmount.Value == 0
                    ? null
                    : decimal.Round(entity.EstimatedGrossProfitAmount.Value / entity.QuotationAmount.Value * 100m, 4, MidpointRounding.AwayFromZero);
            }

            _db.ProjectWorkflowForms.Add(entity);
            AddProjectStatusLog(projectId, string.Empty, ProjectWorkflowFormStatuses.Draft, "CreateBidCostAnalysisAgentDraft", "建立工程投標成本分析表 V01 AI 初始草稿", currentEmployeeId, entity.FormNo);
            await _db.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }

        public async Task<int> SaveAsync(ProjectWorkflowFormEditDto input, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var project = await _db.Projects.FirstOrDefaultAsync(x => x.Id == input.ProjectId && x.IsActive, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案資料。");
            var formTypeCode = NormalizeType(input.FormTypeCode);
            ValidateFormAvailability(project, formTypeCode);
            await EnsureBidCostAnalysisMutableAsync(project.Id, formTypeCode, cancellationToken);
            ValidateBusinessFields(input, formTypeCode);

            var now = DateTime.UtcNow;
            ProjectWorkflowForm entity;
            if (input.Id.HasValue)
            {
                entity = await _db.ProjectWorkflowForms.FirstOrDefaultAsync(x => x.Id == input.Id.Value && x.IsActive, cancellationToken)
                    ?? throw new KeyNotFoundException("找不到指定的流程表單。");
                if (entity.ProjectId != input.ProjectId || entity.FormTypeCode != formTypeCode)
                {
                    throw new InvalidOperationException("流程表單與專案資料不一致。");
                }
                if (entity.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis)
                {
                    if (entity.StatusCode is not (ProjectWorkflowFormStatuses.Draft or ProjectWorkflowFormStatuses.ReadyForSubmission))
                        throw new InvalidOperationException("工程投標成本分析表送出紙本簽核後即鎖定；只有草稿或待送簽狀態可以編輯。");
                    if (entity.StatusCode == ProjectWorkflowFormStatuses.ReadyForSubmission)
                    {
                        entity.StatusCode = ProjectWorkflowFormStatuses.Draft;
                        entity.SignatureGeneratedAt = null;
                        entity.SignaturePdfFileMasterId = null;
                    }
                }
                else if (entity.StatusCode is not (ProjectWorkflowFormStatuses.Draft or ProjectWorkflowFormStatuses.Returned))
                {
                    throw new InvalidOperationException("表單送簽後即鎖定；只有草稿或退回狀態可以編輯。");
                }
                ApplyInput(entity, input);
                entity.UpdatedAt = now;
                entity.UpdatedById = currentEmployeeId;
            }
            else
            {
                // 工程投標成本分析表為選用，可直接建立；開標報告仍需先標記已投標。
                if (IsBidClosingDocument(formTypeCode) && NormalizeStage(project.ProjectStageCode) != "SUBMITTED")
                {
                    throw new InvalidOperationException("只有已標記投標的備標案可以建立「開標報告」或「備標結案通知書」。");
                }

                var hasAny = await _db.ProjectWorkflowForms.AnyAsync(x => x.ProjectId == input.ProjectId && x.FormTypeCode == formTypeCode && x.IsActive, cancellationToken);
                if (hasAny)
                {
                    throw new InvalidOperationException(formTypeCode switch
                    {
                        ProjectWorkflowFormTypes.QuotationAuthorization => "報價授權單已有版本；如需調整請使用「新增版本」。",
                        ProjectWorkflowFormTypes.BidCostAnalysis => "工程投標成本分析表已有版本；如需調整請使用「新增版本」。",
                        _ => "此專案已有相同類型的有效表單，請開啟既有表單編輯。"
                    });
                }
                if (IsBidClosingDocument(formTypeCode))
                {
                    var hasOtherFinalDocument = await _db.ProjectWorkflowForms.AnyAsync(x => x.ProjectId == input.ProjectId && x.IsActive
                        && (x.FormTypeCode == ProjectWorkflowFormTypes.BidOpeningReport
                            || x.FormTypeCode == ProjectWorkflowFormTypes.BidClosingNotice
                            || x.FormTypeCode == ProjectWorkflowFormTypes.BidClosingReport), cancellationToken);
                    if (hasOtherFinalDocument)
                        throw new InvalidOperationException("此備標案已建立開標報告或備標結案通知書，不可重複建立另一種結案文件。");
                }

                entity = new ProjectWorkflowForm
                {
                    ProjectId = input.ProjectId,
                    FormTypeCode = formTypeCode,
                    VersionNo = 1,
                    IsCurrent = true,
                    FormNo = BuildFormNo(project.ProjectNo, formTypeCode, 1),
                    StatusCode = ProjectWorkflowFormStatuses.Draft,
                    CreatedAt = now,
                    CreatedById = currentEmployeeId,
                    IsActive = true
                };
                ApplyInput(entity, input);
                if (IsBidClosingDocument(formTypeCode))
                {
                    entity.ReferencedQuotationAuthorizationFormId = project.SelectedQuotationAuthorizationFormId;
                }
                _db.ProjectWorkflowForms.Add(entity);
                AddProjectStatusLog(input.ProjectId, string.Empty, ProjectWorkflowFormStatuses.Draft, "CreateWorkflowForm", $"建立{ProjectWorkflowFormTypes.GetName(formTypeCode)}", currentEmployeeId, entity.FormNo);
            }

            if (formTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization && entity.IsCurrent)
            {
                project.QuotationAuthorizationStatusCode = entity.StatusCode;
                project.LastModifiedBy = currentEmployeeId;
                project.LastModifiedDate = now;
            }

            await _db.SaveChangesAsync(cancellationToken);
            return entity.Id;
        }

        public async Task MarkReadyForSubmissionAsync(int id, int signaturePdfFileMasterId, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await GetRequiredAsync(id, cancellationToken);
            if (entity.FormTypeCode != ProjectWorkflowFormTypes.BidCostAnalysis)
                throw new InvalidOperationException("只有工程投標成本分析表需要產生紙本簽核版。");
            if (entity.StatusCode != ProjectWorkflowFormStatuses.Draft)
                throw new InvalidOperationException("只有草稿版本可以產生紙本簽核版。");
            entity.StatusCode = ProjectWorkflowFormStatuses.ReadyForSubmission;
            entity.SignatureGeneratedAt = DateTime.UtcNow;
            entity.SignaturePdfFileMasterId = signaturePdfFileMasterId;
            entity.UpdatedAt = DateTime.UtcNow;
            entity.UpdatedById = currentEmployeeId;
            AddProjectStatusLog(entity.ProjectId, ProjectWorkflowFormStatuses.Draft, ProjectWorkflowFormStatuses.ReadyForSubmission, "GenerateBidCostSignaturePdf", "02 工程投標成本分析表", currentEmployeeId, $"V{entity.VersionNo:00} 已產生紙本簽核版");
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task SubmitAsync(int id, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await GetRequiredAsync(id, cancellationToken);
            await EnsureBidCostAnalysisMutableAsync(entity.ProjectId, entity.FormTypeCode, cancellationToken);
            if (entity.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis)
            {
                if (entity.StatusCode != ProjectWorkflowFormStatuses.ReadyForSubmission || !entity.SignaturePdfFileMasterId.HasValue)
                    throw new InvalidOperationException("工程投標成本分析表必須先產生並確認紙本簽核版 PDF，才能送出紙本簽核。");
            }
            else if (entity.StatusCode is not (ProjectWorkflowFormStatuses.Draft or ProjectWorkflowFormStatuses.Returned))
            {
                throw new InvalidOperationException("只有草稿或退回狀態可以送紙本簽核。");
            }

            var input = ToEditDto(entity);
            ValidateBusinessFields(input, entity.FormTypeCode);
            await ValidatePrerequisiteAsync(entity.ProjectId, entity.FormTypeCode, cancellationToken);

            if (entity.FormTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization)
            {
                var approvedCost = await _db.ProjectWorkflowForms.AsNoTracking()
                    .Where(x => x.ProjectId == entity.ProjectId && x.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis && x.IsActive && x.StatusCode == ProjectWorkflowFormStatuses.Approved)
                    .OrderByDescending(x => x.VersionNo)
                    .FirstOrDefaultAsync(cancellationToken);
                if (approvedCost == null)
                    throw new InvalidOperationException("報價授權單送簽前，必須先完成一個已核准的工程投標成本分析版本。");
                entity.ReferencedBidCostAnalysisFormId = approvedCost.Id;
            }

            entity.StatusCode = ProjectWorkflowFormStatuses.Submitted;
            entity.SubmittedAt = DateTime.UtcNow;
            entity.SubmittedById = currentEmployeeId;
            entity.UpdatedAt = DateTime.UtcNow;
            entity.UpdatedById = currentEmployeeId;
            AddProjectStatusLog(entity.ProjectId, input.StatusCode, ProjectWorkflowFormStatuses.Submitted, "SubmitWorkflowForm", ProjectWorkflowFormTypes.GetName(entity.FormTypeCode), currentEmployeeId, "送紙本簽核");
            if (entity.FormTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization && entity.IsCurrent)
            {
                var project = await _db.Projects.FirstAsync(x => x.Id == entity.ProjectId, cancellationToken);
                project.QuotationAuthorizationStatusCode = ProjectWorkflowFormStatuses.Submitted;
                project.LastModifiedBy = currentEmployeeId;
                project.LastModifiedDate = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task ApproveAsync(int id, long? currentEmployeeId, bool requireSignedPaper, CancellationToken cancellationToken = default)
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            var entity = await _db.ProjectWorkflowForms.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的流程表單。");
            await EnsureBidCostAnalysisMutableAsync(entity.ProjectId, entity.FormTypeCode, cancellationToken);
            if (entity.StatusCode != ProjectWorkflowFormStatuses.Submitted)
            {
                throw new InvalidOperationException("只有已送簽的表單可以核准。");
            }

            await ValidatePrerequisiteAsync(entity.ProjectId, entity.FormTypeCode, cancellationToken);
            if (requireSignedPaper)
            {
                var hasSignedPaper = await _db.ProjectWorkflowFormAttachments.AsNoTracking().AnyAsync(x =>
                    x.ProjectWorkflowFormId == entity.Id && x.AttachmentTypeCode == "APPROVAL_DOCUMENT" &&
                    x.IsActive && x.DeletedAt == null, cancellationToken);
                if (!hasSignedPaper)
                {
                    throw new InvalidOperationException("請先上傳已完成紙本簽核的 PDF 文件，才能確認核准。");
                }
            }

            var project = await _db.Projects.FirstOrDefaultAsync(x => x.Id == entity.ProjectId && x.IsActive, cancellationToken)
                ?? throw new KeyNotFoundException("找不到指定的專案資料。");

            var projectStageBeforeClosing = project.ProjectStageCode;
            if (IsBidClosingDocument(entity.FormTypeCode))
            {
                ApplyBidClosingResult(project, entity, currentEmployeeId);
            }

            entity.StatusCode = ProjectWorkflowFormStatuses.Approved;
            entity.ApprovedAt = DateTime.UtcNow;
            entity.ApprovedById = currentEmployeeId;
            entity.UpdatedAt = DateTime.UtcNow;
            entity.UpdatedById = currentEmployeeId;
            var approveStep = IsBidClosingDocument(entity.FormTypeCode)
                ? $"04 {ProjectWorkflowFormTypes.GetName(entity.FormTypeCode)}"
                : ProjectWorkflowFormTypes.GetName(entity.FormTypeCode);
            AddProjectStatusLog(entity.ProjectId, ProjectWorkflowFormStatuses.Submitted, ProjectWorkflowFormStatuses.Approved, "ApproveWorkflowForm", approveStep, currentEmployeeId, requireSignedPaper ? "紙本簽核完成" : "Development / Local 核准，不要求簽核 PDF");
            var shouldAutoConvert = entity.FormTypeCode == ProjectWorkflowFormTypes.BidOpeningReport
                && string.Equals(entity.BidResultCode, "AWARDED", StringComparison.OrdinalIgnoreCase);
            if (IsBidClosingDocument(entity.FormTypeCode))
            {
                AddProjectStatusLog(entity.ProjectId, projectStageBeforeClosing, project.ProjectStageCode, "CloseBidProcess", $"04 {ProjectWorkflowFormTypes.GetName(entity.FormTypeCode)}", currentEmployeeId, $"備標流程結案；結果：{entity.BidResultCode}");
            }
            if (entity.FormTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization && entity.IsCurrent)
            {
                project.QuotationAuthorizationStatusCode = ProjectWorkflowFormStatuses.Approved;
                project.LastModifiedBy = currentEmployeeId;
                project.LastModifiedDate = DateTime.UtcNow;
            }

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            await transaction.DisposeAsync();

            // 開標報告核准且得標時，依既有 B→D 轉正式流程自動建立正式專案與專案授權單草稿。
            if (shouldAutoConvert)
            {
                var conversion = await _projectService.GetBidConversionForCreateAsync(entity.ProjectId, cancellationToken);
                conversion.CarryCoreMembers = true;
                conversion.ConversionNote = "開標報告核准後自動轉正式專案";
                await _projectService.ConvertBidToFormalProjectAsync(conversion, currentEmployeeId, cancellationToken);
            }
        }

        public async Task ReturnAsync(int id, string? reason, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await GetRequiredAsync(id, cancellationToken);
            if (entity.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis)
            {
                await VoidAsync(id, reason, "REJECTED", currentEmployeeId, cancellationToken);
                return;
            }
            await EnsureBidCostAnalysisMutableAsync(entity.ProjectId, entity.FormTypeCode, cancellationToken);
            if (entity.StatusCode != ProjectWorkflowFormStatuses.Submitted)
            {
                throw new InvalidOperationException("只有已送簽的表單可以退回。");
            }

            entity.StatusCode = ProjectWorkflowFormStatuses.Returned;
            if (!string.IsNullOrWhiteSpace(reason))
            {
                entity.Notes = string.IsNullOrWhiteSpace(entity.Notes)
                    ? $"退回原因：{reason.Trim()}"
                    : $"{entity.Notes}\n退回原因：{reason.Trim()}";
            }
            entity.UpdatedAt = DateTime.UtcNow;
            entity.UpdatedById = currentEmployeeId;
            AddProjectStatusLog(entity.ProjectId, ProjectWorkflowFormStatuses.Submitted, ProjectWorkflowFormStatuses.Returned, "ReturnWorkflowForm", ProjectWorkflowFormTypes.GetName(entity.FormTypeCode), currentEmployeeId, reason);
            if (entity.FormTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization && entity.IsCurrent)
            {
                var project = await _db.Projects.FirstAsync(x => x.Id == entity.ProjectId, cancellationToken);
                project.QuotationAuthorizationStatusCode = ProjectWorkflowFormStatuses.Returned;
                project.LastModifiedBy = currentEmployeeId;
                project.LastModifiedDate = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync(cancellationToken);
        }


        public async Task DeleteAsync(int id, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await GetRequiredAsync(id, cancellationToken);
            await EnsureBidCostAnalysisMutableAsync(entity.ProjectId, entity.FormTypeCode, cancellationToken);
            if (entity.StatusCode != ProjectWorkflowFormStatuses.Draft)
            {
                throw new InvalidOperationException("只有尚未送簽的草稿可以實體刪除。已送簽表單只能作廢。");
            }

            AddProjectStatusLog(entity.ProjectId, entity.StatusCode, "DELETED", "DeleteWorkflowForm", ProjectWorkflowFormTypes.GetName(entity.FormTypeCode), currentEmployeeId, "草稿實體刪除");
            _db.ProjectWorkflowForms.Remove(entity);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public async Task VoidAsync(int id, string? reason, string? voidType, long? currentEmployeeId, CancellationToken cancellationToken = default)
        {
            var entity = await GetRequiredAsync(id, cancellationToken);
            await EnsureBidCostAnalysisMutableAsync(entity.ProjectId, entity.FormTypeCode, cancellationToken);
            if (entity.StatusCode == ProjectWorkflowFormStatuses.Approved)
                throw new InvalidOperationException("已核准版本為終態，不可作廢或建立下一版。");
            if (entity.StatusCode == ProjectWorkflowFormStatuses.Void)
                throw new InvalidOperationException("表單已作廢。");
            if (entity.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis && string.IsNullOrWhiteSpace(reason))
                throw new InvalidOperationException("工程投標成本分析表作廢時必須填寫原因。");

            var oldStatus = entity.StatusCode;
            entity.StatusCode = ProjectWorkflowFormStatuses.Void;
            entity.IsCurrent = true;
            entity.VoidedAt = DateTime.UtcNow;
            entity.VoidedById = currentEmployeeId;
            entity.VoidReason = string.IsNullOrWhiteSpace(reason) ? "表單作廢" : reason.Trim();
            entity.VoidType = string.IsNullOrWhiteSpace(voidType) ? "MANUAL" : voidType.Trim().ToUpperInvariant();
            entity.UpdatedAt = DateTime.UtcNow;
            entity.UpdatedById = currentEmployeeId;
            AddProjectStatusLog(entity.ProjectId, oldStatus, ProjectWorkflowFormStatuses.Void, "VoidWorkflowForm", ProjectWorkflowFormTypes.GetName(entity.FormTypeCode), currentEmployeeId, entity.VoidReason);
            await _db.SaveChangesAsync(cancellationToken);
        }

        public Task<bool> HasApprovedAsync(int projectId, string formTypeCode, CancellationToken cancellationToken = default)
        {
            formTypeCode = NormalizeType(formTypeCode);
            return _db.ProjectWorkflowForms.AsNoTracking().AnyAsync(x =>
                x.ProjectId == projectId && x.FormTypeCode == formTypeCode &&
                x.StatusCode == ProjectWorkflowFormStatuses.Approved && x.IsActive, cancellationToken);
        }

        private async Task ValidatePrerequisiteAsync(int projectId, string formTypeCode, CancellationToken cancellationToken)
        {
            if (IsBidClosingDocument(formTypeCode))
            {
                var project = await _db.Projects.AsNoTracking().FirstAsync(x => x.Id == projectId, cancellationToken);
                if (NormalizeStage(project.ProjectStageCode) != "SUBMITTED")
                {
                    throw new InvalidOperationException("必須先完成正式投標，才能送出開標報告或備標結案通知書。");
                }
            }
            else if (formTypeCode == ProjectWorkflowFormTypes.ProjectAuthorization)
            {
                var project = await _db.Projects.AsNoTracking().FirstAsync(x => x.Id == projectId, cancellationToken);
                var stage = NormalizeStage(project.ProjectStageCode);
                if (stage is "CONTRACTED" or "EXECUTING")
                {
                    var sourceBidId = await _db.ProjectBidConversions.AsNoTracking()
                        .Where(x => x.IsActive && x.FormalProjectId == projectId)
                        .Select(x => (int?)x.BidProjectId)
                        .FirstOrDefaultAsync(cancellationToken);
                    if (!sourceBidId.HasValue)
                        throw new InvalidOperationException("找不到專案授權單對應的來源備標案。");
                    await RequireBidFinalDocumentApprovedAsync(sourceBidId.Value, cancellationToken);
                }
                else
                {
                    await RequireBidFinalDocumentApprovedAsync(projectId, cancellationToken);
                    if (stage != "AWARDED")
                        throw new InvalidOperationException("只有已得標或已轉正式的專案可以送出專案授權單。");
                }
            }
        }

        private void AddProjectStatusLog(int projectId, string oldStatus, string newStatus, string action, string stepName, long? employeeId, string? remark)
        {
            var changedByName = employeeId.HasValue
                ? _db.Employees.AsNoTracking().Where(x => x.Id == employeeId.Value).Select(x => x.DisplayName).FirstOrDefault()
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

        private async Task RequireApprovedAsync(int projectId, string formTypeCode, CancellationToken cancellationToken)
        {
            if (!await HasApprovedAsync(projectId, formTypeCode, cancellationToken))
            {
                throw new InvalidOperationException($"請先完成「{ProjectWorkflowFormTypes.GetName(formTypeCode)}」核准。");
            }
        }

        private static void ValidateFormAvailability(ProjectEntity project, string formTypeCode)
        {
            var stage = NormalizeStage(project.ProjectStageCode);
            if (formTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization)
            {
                if (stage != "BIDDING")
                    throw new InvalidOperationException("報價授權單版本僅能在尚未標記已投標的備標階段建立或異動。");
                return;
            }

            if (formTypeCode == ProjectWorkflowFormTypes.ProjectAuthorization)
            {
                if (stage is not ("AWARDED" or "CONVERTED" or "CONTRACTED" or "EXECUTING"))
                    throw new InvalidOperationException("專案授權單僅適用於已得標或已轉正式的專案。");
                return;
            }

            var bidStages = new[] { "BIDDING", "SUBMITTED", "AWARDED", "LOST", "CANCELLED", "CONVERTED" };
            if (!bidStages.Contains(stage))
            {
                throw new InvalidOperationException("這些流程表單僅適用於備標／投標案件。");
            }
        }

        private async Task<string?> GetCurrentQuotationAuthorizationStatusAsync(int projectId, CancellationToken cancellationToken)
        {
            return await _db.ProjectWorkflowForms.AsNoTracking()
                .Where(x => x.ProjectId == projectId
                    && x.FormTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization
                    && x.IsActive
                    && x.IsCurrent)
                .OrderByDescending(x => x.VersionNo)
                .Select(x => x.StatusCode)
                .FirstOrDefaultAsync(cancellationToken);
        }

        private async Task EnsureBidCostAnalysisMutableAsync(int projectId, string formTypeCode, CancellationToken cancellationToken)
        {
            if (formTypeCode != ProjectWorkflowFormTypes.BidCostAnalysis) return;
            var quotationStatus = await GetCurrentQuotationAuthorizationStatusAsync(projectId, cancellationToken);
            if (string.Equals(quotationStatus, ProjectWorkflowFormStatuses.Approved, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("目前報價授權單版本已核准，既有工程投標成本分析表僅供查閱，不可再修改。");
            }
        }

        private static void ValidateBusinessFields(ProjectWorkflowFormEditDto input, string formTypeCode)
        {
            if (string.IsNullOrWhiteSpace(input.ProjectNameSnapshot))
                throw new InvalidOperationException("標案／專案名稱不可空白。");

            if (formTypeCode == ProjectWorkflowFormTypes.QuotationAuthorization)
            {
                if (string.IsNullOrWhiteSpace(input.TenderAgencySnapshot)) throw new InvalidOperationException("報價授權單必須填寫招標機關。");
                if (!input.BidDueDate.HasValue) throw new InvalidOperationException("報價授權單必須填寫截標日期。");
                if (!input.QuotationAmount.HasValue || input.QuotationAmount <= 0) throw new InvalidOperationException("報價授權單必須填寫有效的授權報價金額。");
            }
            else if (formTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis)
            {
                if (!input.EstimatedCostAmount.HasValue || input.EstimatedCostAmount <= 0) throw new InvalidOperationException("工程投標成本分析表必須填寫預估成本。");
                // 招標預算是標案來源資料，只供成本／預算比較，不是使用者在成本分析表輸入的建議報價，亦不得限制成本必須低於招標預算。
            }
            else if (formTypeCode == ProjectWorkflowFormTypes.BidOpeningReport || formTypeCode == ProjectWorkflowFormTypes.BidClosingReport)
            {
                var result = (input.BidResultCode ?? string.Empty).Trim().ToUpperInvariant();
                if (result is not ("AWARDED" or "LOST")) throw new InvalidOperationException("開標報告請選擇得標或未得標。");
                if (result == "AWARDED" && (!input.AwardAmount.HasValue || input.AwardAmount <= 0)) throw new InvalidOperationException("得標案件必須填寫決標金額。");
                if (result == "LOST" && string.IsNullOrWhiteSpace(input.ResultReason)) throw new InvalidOperationException("未得標案件必須填寫未得標原因。");
            }
            else if (formTypeCode == ProjectWorkflowFormTypes.BidClosingNotice)
            {
                var result = (input.BidResultCode ?? string.Empty).Trim().ToUpperInvariant();
                if (result is not ("CANCELLED" or "NO_BID" or "VOID")) throw new InvalidOperationException("備標結案通知書請選擇取消投標、不投標或作廢。");
                if (string.IsNullOrWhiteSpace(input.ResultReason)) throw new InvalidOperationException("備標結案通知書必須填寫結案原因。");
            }
            else if (formTypeCode == ProjectWorkflowFormTypes.ProjectAuthorization)
            {
                if (!input.ProjectManagerIdSnapshot.HasValue || input.ProjectManagerIdSnapshot <= 0) throw new InvalidOperationException("專案授權單必須指定專案經理。");
                if (!input.ContractStartDate.HasValue || !input.ContractEndDate.HasValue) throw new InvalidOperationException("專案授權單必須填寫合約起訖日。");
                if (input.ContractEndDate < input.ContractStartDate) throw new InvalidOperationException("合約完成日不可早於合約起始日。");
            }
        }

        private static ProjectWorkflowFormEditDto CreateFromProject(ProjectEntity project, string formTypeCode)
        {
            return new ProjectWorkflowFormEditDto
            {
                ProjectId = project.Id,
                FormTypeCode = formTypeCode,
                FormTypeName = ProjectWorkflowFormTypes.GetName(formTypeCode),
                VersionNo = 1,
                IsCurrent = true,
                ReferencedQuotationAuthorizationFormId = IsBidClosingDocument(formTypeCode) ? project.SelectedQuotationAuthorizationFormId : null,
                StatusCode = ProjectWorkflowFormStatuses.Draft,
                StatusName = ProjectWorkflowFormStatuses.GetName(ProjectWorkflowFormStatuses.Draft),
                ProjectNoSnapshot = project.ProjectNo,
                ProjectNameSnapshot = project.BidName ?? project.ProjectNameCN,
                TenderAgencySnapshot = project.TenderAgency,
                OwnerIdSnapshot = project.OwnerID,
                OrdererIdSnapshot = project.OrdererID,
                ProjectManagerIdSnapshot = project.ProjectManagerID,
                SiteManagerIdSnapshot = project.SiteManagerID,
                ProjectAssistantIdSnapshot = project.ProjectAssistantID,
                ProjectEngineerIdSnapshot = project.ProjectEngineerID,
                BidDate = project.BidDate,
                BidDueDate = project.BidDueDate,
                BidOpeningDate = project.BidOpeningDate,
                BidAmount = project.BidAmount,
                QuotationAmount = project.BidAmount,
                BidResultCode = project.BidResultCode,
                AwardAmount = project.BidAmount,
                AwardDate = project.AwardDate,
                AddressSnapshot = project.Address,
                ContractStartDate = project.ContractStartDate,
                ContractEndDate = project.ContractEndDate,
                WarrantyStartDate = project.WarrantyStartDate,
                WarrantyEndDate = project.WarrantyEndDate
            };
        }

        private static ProjectWorkflowFormDto ToListDto(ProjectWorkflowForm x) => new()
        {
            Id = x.Id,
            ProjectId = x.ProjectId,
            FormTypeCode = x.FormTypeCode,
            FormTypeName = ProjectWorkflowFormTypes.GetName(x.FormTypeCode),
            FormNo = x.FormNo,
            VersionNo = x.VersionNo,
            IsCurrent = x.IsCurrent,
            ReferencedQuotationAuthorizationFormId = x.ReferencedQuotationAuthorizationFormId,
            ReferencedBidCostAnalysisFormId = x.ReferencedBidCostAnalysisFormId,
            StatusCode = x.StatusCode,
            StatusName = ProjectWorkflowFormStatuses.GetName(x.StatusCode),
            ProjectNo = x.ProjectNoSnapshot ?? string.Empty,
            ProjectName = x.ProjectNameSnapshot ?? string.Empty,
            EstimatedCostAmount = x.EstimatedCostAmount,
            QuotationAmount = x.QuotationAmount ?? x.BidAmount,
            SignatureGeneratedAt = x.SignatureGeneratedAt,
            SubmittedAt = x.SubmittedAt,
            ApprovedAt = x.ApprovedAt,
            VoidedAt = x.VoidedAt,
            VoidReason = x.VoidReason,
            VoidType = x.VoidType,
            VersionSource = x.VersionSource
        };

        private static ProjectWorkflowFormEditDto ToEditDto(ProjectWorkflowForm x) => new()
        {
            Id = x.Id,
            ProjectId = x.ProjectId,
            FormTypeCode = x.FormTypeCode,
            FormTypeName = ProjectWorkflowFormTypes.GetName(x.FormTypeCode),
            FormNo = x.FormNo,
            VersionNo = x.VersionNo,
            IsCurrent = x.IsCurrent,
            ReferencedQuotationAuthorizationFormId = x.ReferencedQuotationAuthorizationFormId,
            ReferencedBidCostAnalysisFormId = x.ReferencedBidCostAnalysisFormId,
            StatusCode = x.StatusCode,
            StatusName = ProjectWorkflowFormStatuses.GetName(x.StatusCode),
            ProjectNoSnapshot = x.ProjectNoSnapshot,
            ProjectNameSnapshot = x.ProjectNameSnapshot,
            TenderAgencySnapshot = x.TenderAgencySnapshot,
            OwnerIdSnapshot = x.OwnerIdSnapshot,
            OrdererIdSnapshot = x.OrdererIdSnapshot,
            ProjectManagerIdSnapshot = x.ProjectManagerIdSnapshot,
            SiteManagerIdSnapshot = x.SiteManagerIdSnapshot,
            ProjectAssistantIdSnapshot = x.ProjectAssistantIdSnapshot,
            ProjectEngineerIdSnapshot = x.ProjectEngineerIdSnapshot,
            BidDate = x.BidDate,
            BidDueDate = x.BidDueDate,
            BidOpeningDate = x.BidOpeningDate,
            BidAmount = x.BidAmount,
            EstimatedCostAmount = x.EstimatedCostAmount,
            QuotationAmount = x.QuotationAmount ?? x.BidAmount,
            EstimatedGrossProfitAmount = x.EstimatedGrossProfitAmount,
            EstimatedGrossMarginRate = x.EstimatedGrossMarginRate,
            BidResultCode = x.BidResultCode,
            AwardVendorName = x.AwardVendorName,
            AwardAmount = x.AwardAmount,
            AwardDate = x.AwardDate,
            ResultReason = x.ResultReason,
            AddressSnapshot = x.AddressSnapshot,
            ContractStartDate = x.ContractStartDate,
            ContractEndDate = x.ContractEndDate,
            WarrantyStartDate = x.WarrantyStartDate,
            WarrantyEndDate = x.WarrantyEndDate,
            Notes = x.Notes,
            SignatureGeneratedAt = x.SignatureGeneratedAt,
            SignaturePdfFileMasterId = x.SignaturePdfFileMasterId,
            SubmittedAt = x.SubmittedAt,
            SubmittedById = x.SubmittedById,
            ApprovedAt = x.ApprovedAt,
            ApprovedById = x.ApprovedById,
            ApprovedPdfFileMasterId = x.ApprovedPdfFileMasterId,
            VoidedAt = x.VoidedAt,
            VoidedById = x.VoidedById,
            VoidReason = x.VoidReason,
            VoidType = x.VoidType,
            PreviousVersionId = x.PreviousVersionId,
            VersionSource = x.VersionSource,
            CostItems = DeserializeCostItems(x.PayloadJson)
        };

        private static List<ProjectWorkflowCostItemEditDto> NormalizeCostItemsForSave(IEnumerable<ProjectWorkflowCostItemEditDto>? items)
        {
            return (items ?? Array.Empty<ProjectWorkflowCostItemEditDto>())
                .Where(x => !string.IsNullOrWhiteSpace(x.ItemName)
                            || x.SuggestedAmount.HasValue
                            || x.Amount.HasValue
                            || x.Quantity.HasValue
                            || x.UnitPrice.HasValue)
                .Select(x =>
                {
                    // 486：分類層不再以 Quantity / UnitPrice 形成顯示金額。
                    // 舊資料若尚未有 SuggestedAmount，僅於相容轉換時以既有 Amount / legacy 計算值作初始建議值。
                    var legacyAmount = x.Amount ?? (x.Quantity.HasValue && x.UnitPrice.HasValue
                        ? x.Quantity.Value * x.UnitPrice.Value
                        : (decimal?)null);
                    // 495：手動決定的成本項目沒有成本明細時，建議金額固定為 0；
                    // 採用金額由明確的 IsAmountManuallyDecided 保護，不以金額是否相同推測。
                    var suggestedAmount = x.SuggestedAmount ?? (x.IsAmountManuallyDecided ? 0m : legacyAmount);
                    var adoptedAmount = x.IsAmountManuallyDecided
                        ? (x.Amount ?? suggestedAmount)
                        : suggestedAmount;

                    return new ProjectWorkflowCostItemEditDto
                    {
                        ItemName = x.ItemName?.Trim(),
                        SuggestedAmount = suggestedAmount,
                        Amount = adoptedAmount,
                        IsAmountManuallyDecided = x.IsAmountManuallyDecided && x.Amount.HasValue,
                        // Legacy metadata kept only for existing Agent / source compatibility.
                        Unit = x.Unit?.Trim(),
                        Quantity = x.Quantity,
                        UnitPrice = x.UnitPrice,
                        Category = x.Category?.Trim(),
                        SourceReference = x.SourceReference?.Trim(),
                        Notes = x.Notes?.Trim()
                    };
                })
                .ToList();
        }

        private static string SerializeCostItems(IEnumerable<ProjectWorkflowCostItemEditDto>? items)
            => JsonSerializer.Serialize(NormalizeCostItemsForSave(items));

        private static List<ProjectWorkflowCostItemEditDto> DeserializeCostItems(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new();
            try
            {
                return JsonSerializer.Deserialize<List<ProjectWorkflowCostItemEditDto>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
            }
            catch
            {
                return new();
            }
        }

        private static void ApplyInput(ProjectWorkflowForm entity, ProjectWorkflowFormEditDto input)
        {
            entity.ProjectNoSnapshot = input.ProjectNoSnapshot?.Trim();
            entity.ProjectNameSnapshot = input.ProjectNameSnapshot?.Trim();
            entity.TenderAgencySnapshot = input.TenderAgencySnapshot?.Trim();
            entity.OwnerIdSnapshot = input.OwnerIdSnapshot;
            entity.OrdererIdSnapshot = input.OrdererIdSnapshot;
            entity.ProjectManagerIdSnapshot = input.ProjectManagerIdSnapshot;
            entity.SiteManagerIdSnapshot = input.SiteManagerIdSnapshot;
            entity.ProjectAssistantIdSnapshot = input.ProjectAssistantIdSnapshot;
            entity.ProjectEngineerIdSnapshot = input.ProjectEngineerIdSnapshot;
            entity.BidDate = input.BidDate;
            entity.BidDueDate = input.BidDueDate;
            entity.BidOpeningDate = input.BidOpeningDate;
            entity.BidAmount = input.BidAmount;
            entity.EstimatedCostAmount = input.EstimatedCostAmount;
            entity.QuotationAmount = input.QuotationAmount;
            if (entity.FormTypeCode == ProjectWorkflowFormTypes.BidCostAnalysis)
            {
                var costItems = NormalizeCostItemsForSave(input.CostItems);
                entity.PayloadJson = JsonSerializer.Serialize(costItems);
                if (costItems.Count > 0)
                {
                    // 預估成本一律採用 PM 最終採用金額；未人工決定時已在 Normalize 階段回退建議金額。
                    entity.EstimatedCostAmount = costItems.Sum(x => x.Amount ?? 0m);
                }
                else
                {
                    entity.EstimatedCostAmount = null;
                }
            }
            if (entity.QuotationAmount.HasValue && entity.EstimatedCostAmount.HasValue)
            {
                entity.EstimatedGrossProfitAmount = entity.QuotationAmount.Value - entity.EstimatedCostAmount.Value;
                entity.EstimatedGrossMarginRate = entity.QuotationAmount.Value == 0 ? null : entity.EstimatedGrossProfitAmount / entity.QuotationAmount.Value * 100m;
            }
            else
            {
                entity.EstimatedGrossProfitAmount = input.EstimatedGrossProfitAmount;
                entity.EstimatedGrossMarginRate = input.EstimatedGrossMarginRate;
            }
            entity.BidResultCode = input.BidResultCode?.Trim().ToUpperInvariant();
            entity.AwardVendorName = input.AwardVendorName?.Trim();
            entity.AwardAmount = input.AwardAmount;
            entity.AwardDate = input.AwardDate;
            entity.ResultReason = input.ResultReason?.Trim();
            entity.AddressSnapshot = input.AddressSnapshot?.Trim();
            entity.ContractStartDate = input.ContractStartDate;
            entity.ContractEndDate = input.ContractEndDate;
            entity.WarrantyStartDate = input.WarrantyStartDate;
            entity.WarrantyEndDate = input.WarrantyEndDate;
            entity.Notes = input.Notes?.Trim();
        }

        private static void ApplyBidClosingResult(ProjectEntity project, ProjectWorkflowForm form, long? currentEmployeeId)
        {
            var result = (form.BidResultCode ?? string.Empty).Trim().ToUpperInvariant();
            project.BidResultCode = result;
            project.AwardDate = result == "AWARDED" ? (form.AwardDate ?? DateTime.UtcNow.Date) : null;
            project.LostReason = result == "AWARDED" ? null : form.ResultReason;
            project.ProjectStageCode = result switch
            {
                "AWARDED" => "AWARDED",
                "LOST" => "LOST",
                "CANCELLED" or "NO_BID" or "VOID" => "CANCELLED",
                _ => project.ProjectStageCode
            };
            if (form.AwardAmount.HasValue && result == "AWARDED") project.BidAmount = form.AwardAmount;
            project.LastModifiedBy = currentEmployeeId;
            project.LastModifiedDate = DateTime.UtcNow;
        }

        private async Task<ProjectWorkflowForm> GetRequiredAsync(int id, CancellationToken cancellationToken)
            => await _db.ProjectWorkflowForms.FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken)
               ?? throw new KeyNotFoundException("找不到指定的流程表單。");

        private static string NormalizeType(string? code)
        {
            var value = (code ?? string.Empty).Trim().ToUpperInvariant();
            if (value is not (ProjectWorkflowFormTypes.QuotationAuthorization or ProjectWorkflowFormTypes.BidCostAnalysis or ProjectWorkflowFormTypes.BidOpeningReport or ProjectWorkflowFormTypes.BidClosingNotice or ProjectWorkflowFormTypes.BidClosingReport or ProjectWorkflowFormTypes.ProjectAuthorization))
                throw new InvalidOperationException("不支援的專案流程表單類型。");
            return value;
        }

        private static bool IsBidClosingDocument(string? formTypeCode)
            => formTypeCode is ProjectWorkflowFormTypes.BidOpeningReport
                or ProjectWorkflowFormTypes.BidClosingNotice
                or ProjectWorkflowFormTypes.BidClosingReport;

        private async Task RequireBidFinalDocumentApprovedAsync(int projectId, CancellationToken cancellationToken)
        {
            var approved = await _db.ProjectWorkflowForms.AsNoTracking().AnyAsync(x =>
                x.ProjectId == projectId && x.IsActive
                && x.StatusCode == ProjectWorkflowFormStatuses.Approved
                && (x.FormTypeCode == ProjectWorkflowFormTypes.BidOpeningReport
                    || x.FormTypeCode == ProjectWorkflowFormTypes.BidClosingReport), cancellationToken);
            if (!approved)
                throw new InvalidOperationException("請先完成『開標報告』核准。得標案件才會建立專案授權單。");
        }

        private static string NormalizeStage(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();
        private static string BuildFormNo(string projectNo, string formTypeCode, int versionNo)
            => $"{projectNo}-{ProjectWorkflowFormTypes.GetPrefix(formTypeCode)}-{versionNo:00}";
    }
}
