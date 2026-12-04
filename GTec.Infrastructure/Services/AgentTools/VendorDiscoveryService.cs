using System.Data;
using System.Text.Json;
using GTec.Application.AgentTools;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.AgentTools;

public sealed class VendorDiscoveryService : IVendorDiscoveryService
{
    private readonly ApplicationDbContext _db;
    public VendorDiscoveryService(ApplicationDbContext db) => _db = db;

    public async Task<VendorDiscoverySettings> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        var values = await _db.SystemSettings.AsNoTracking()
            .Where(x => x.SettingGroup == "VendorDiscovery")
            .ToDictionaryAsync(x => x.SettingKey, x => x.SettingValue, cancellationToken);
        decimal Number(string key, decimal fallback) => values.TryGetValue(key, out var raw) && decimal.TryParse(raw, out var value) ? value : fallback;
        var enabled = values.TryGetValue("VendorDiscovery.Enabled", out var enabledRaw) && bool.TryParse(enabledRaw, out var parsed) && parsed;
        return new VendorDiscoverySettings(enabled, Number("VendorDiscovery.SpecificationWeight", 40), Number("VendorDiscovery.ExistingVendorWeight", 20),
            Number("VendorDiscovery.SourceReliabilityWeight", 15), Number("VendorDiscovery.QualificationWeight", 10),
            Number("VendorDiscovery.ServiceAreaWeight", 10), Number("VendorDiscovery.BrandAuthorizationWeight", 5),
            Number("VendorDiscovery.RecommendedScoreThreshold", 80), Number("VendorDiscovery.SpecificationScoreThreshold", 70),
            Number("VendorDiscovery.PartialScoreThreshold", 60));
    }

    public async Task<IReadOnlyList<VendorDiscoverySearch>> GetListAsync(VendorDiscoveryFilterDto filter, bool canManageAll, string userId, bool excludeFailed = true, CancellationToken cancellationToken = default)
    {
        var q = _db.VendorDiscoverySearches.AsNoTracking().AsQueryable();
        if (!canManageAll) q = q.Where(x => x.CreatedById == userId);
        if (!string.IsNullOrWhiteSpace(filter.SearchNo)) q = q.Where(x => x.SearchNo.Contains(filter.SearchNo));
        if (!string.IsNullOrWhiteSpace(filter.RequirementName)) q = q.Where(x => x.RequirementName.Contains(filter.RequirementName));
        if (filter.ProjectId.HasValue) q = q.Where(x => x.ProjectId == filter.ProjectId);
        if (!string.IsNullOrWhiteSpace(filter.CreatedById) && canManageAll) q = q.Where(x => x.CreatedById == filter.CreatedById);
        if (excludeFailed) q = q.Where(x => x.Status != "Failed");
        if (!string.IsNullOrWhiteSpace(filter.Status)) q = q.Where(x => x.Status == filter.Status);
        if (filter.From.HasValue) q = q.Where(x => x.CreatedAt >= filter.From.Value.Date);
        if (filter.To.HasValue) q = q.Where(x => x.CreatedAt < filter.To.Value.Date.AddDays(1));
        if (filter.IsProjectLevel.HasValue) q = q.Where(x => x.ProjectId.HasValue == filter.IsProjectLevel.Value);
        var items = await q.OrderByDescending(x => x.CreatedAt).Take(500).ToListAsync(cancellationToken);
        var executionIds = items.Where(x => x.CurrentExecutionId.HasValue).Select(x => x.CurrentExecutionId!.Value).ToList();
        var candidates = await _db.VendorDiscoveryCandidates.AsNoTracking().Where(x => x.ExecutionId.HasValue && executionIds.Contains(x.ExecutionId.Value)).ToListAsync(cancellationToken);
        foreach (var item in items) item.Candidates = candidates.Where(x => x.ExecutionId == item.CurrentExecutionId).ToList();
        return items;
    }

    public async Task<VendorDiscoverySearch?> GetAsync(int id, bool tracking, CancellationToken cancellationToken = default)
    {
        var q = tracking ? _db.VendorDiscoverySearches.AsQueryable() : _db.VendorDiscoverySearches.AsNoTracking();
        var entity = await q.Include(x => x.Specifications.Where(s => s.ExecutionId == null)).Include(x => x.Files).Include(x => x.Executions)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entity?.CurrentExecutionId == null) return entity;
        var candidates = await _db.VendorDiscoveryCandidates.AsNoTracking().Where(x => x.ExecutionId == entity.CurrentExecutionId)
            .Include(x => x.Score).Include(x => x.Evidence)
            .Include(x => x.SpecificationMatches).ThenInclude(x => x.Specification)
            .Include(x => x.DecisionAudits).ToListAsync(cancellationToken);
        entity.Candidates = candidates;
        return entity;
    }

    public async Task<VendorDiscoveryEditDto?> GetEditAsync(int id, CancellationToken cancellationToken = default)
    {
        var x = await _db.VendorDiscoverySearches.AsNoTracking().Include(s => s.Specifications.Where(p => p.ExecutionId == null)).FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (x == null) return null;
        return new VendorDiscoveryEditDto
        {
            Id=x.Id, SearchNo=x.SearchNo, RequirementName=x.RequirementName, CostCategory=x.CostCategory,
            RequirementDescription=x.RequirementDescription, Quantity=x.Quantity, ServiceArea=x.ServiceArea,
            PreferredBrands=x.PreferredBrands, ExclusionConditions=x.ExclusionConditions, CandidateCount=x.CandidateCount,
            AllowOverseas=x.AllowOverseas, ProjectId=x.ProjectId, NaturalLanguageInput=x.NaturalLanguageInput,
            ParserResultJson=x.ParserResultJson, ConfirmedSpecificationJson=x.ConfirmedSpecificationJson,
            IsParserResultManuallyModified=x.IsParserResultManuallyModified,
            Specifications=x.Specifications.OrderBy(s=>s.SortOrder).Select(s=>new VendorDiscoverySpecificationDto
            { Id=s.Id, Specification=s.Specification, Type=s.Type, SortOrder=s.SortOrder, IsManuallyModified=s.IsManuallyModified }).ToList()
        };
    }

    public async Task<int> CreateDraftAsync(VendorDiscoveryEditDto model, string userId, string userName, CancellationToken cancellationToken = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var date = DateTime.UtcNow.Date;
        var prefix = $"AGV-{DateTime.Now:yyMMdd}-";
        var last = await _db.VendorDiscoverySearches.Where(x => x.SearchNo.StartsWith(prefix)).OrderByDescending(x => x.SearchNo).Select(x => x.SearchNo).FirstOrDefaultAsync(cancellationToken);
        var sequence = last != null && int.TryParse(last[^3..], out var parsed) ? parsed + 1 : 1;
        if (sequence > 999) throw new InvalidOperationException("當日供應商探索編號已達上限。");
        var entity = new VendorDiscoverySearch
        {
            SearchNo=$"{prefix}{sequence:000}", RequirementName=model.RequirementName.Trim(), CreatedById=userId,
            CreatedByName=userName, CreatedAt=DateTime.UtcNow, UpdatedAt=DateTime.UtcNow, Status="Draft"
        };
        Apply(model, entity);
        entity.Specifications = BuildSpecifications(model);
        _db.VendorDiscoverySearches.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return entity.Id;
    }

    public async Task UpdateDraftAsync(VendorDiscoveryEditDto model, string userId, CancellationToken cancellationToken = default)
    {
        if (!model.Id.HasValue) throw new ArgumentException("缺少搜尋案件識別碼。");
        var entity = await _db.VendorDiscoverySearches.Include(x => x.Specifications.Where(s => s.ExecutionId == null)).FirstOrDefaultAsync(x => x.Id == model.Id, cancellationToken)
            ?? throw new KeyNotFoundException("找不到搜尋案件。");
        if (entity.Status == "Analyzing" || entity.CreatedById != userId) throw new InvalidOperationException("分析執行中不可修改；其餘案件僅建立人可編輯。");
        Apply(model, entity); entity.UpdatedAt = DateTime.UtcNow;
        _db.VendorDiscoverySpecifications.RemoveRange(entity.Specifications);
        entity.Specifications = BuildSpecifications(model);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteDraftAsync(int id, string userId, bool canManageAll, CancellationToken cancellationToken = default)
    {
        var entity = await _db.VendorDiscoverySearches.Include(x => x.Executions).FirstOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw new KeyNotFoundException("找不到搜尋案件。");
        if (entity.Status != "Draft") throw new InvalidOperationException("只有草稿可以刪除。");
        if (!canManageAll && entity.CreatedById != userId) throw new UnauthorizedAccessException();
        if (entity.Executions.Count > 0) throw new InvalidOperationException("已有探索執行歷程的案件不可刪除，以保留 AI Token 與 API 成本紀錄。");
        _db.Remove(entity); await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> StartAsync(int id, string userId, string userName, bool canManageAll, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var entity = await _db.VendorDiscoverySearches.Include(x => x.Specifications.Where(s => s.ExecutionId == null)).Include(x => x.Files).Include(x => x.Executions)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw new KeyNotFoundException("找不到搜尋案件。");
        if (!canManageAll && entity.CreatedById != userId) throw new UnauthorizedAccessException();
        if (entity.Status == "Analyzing" || entity.Executions.Any(x => x.Status == "Analyzing")) throw new InvalidOperationException("目前已有供應商探索正在執行，請等待完成或取消後再試。");
        if (entity.Status is not ("Draft" or "Completed" or "Failed" or "Cancelled")) throw new InvalidOperationException("目前案件狀態不可執行供應商探索。");
        var settings = await GetSettingsAsync(cancellationToken);
        if (!settings.Enabled) throw new InvalidOperationException("系統目前未啟用供應商探索，仍可查看歷史結果。");
        if (settings.WeightTotal != 100) throw new InvalidOperationException("供應商探索評分權重加總必須為 100%。");
        var executionSettings = await _db.SystemSettings.AsNoTracking().Where(x => x.SettingGroup == "VendorDiscovery"
            && (x.SettingKey == "VendorDiscovery.Model" || x.SettingKey == "VendorDiscovery.PromptVersion" || x.SettingKey == "VendorDiscovery.SystemPromptVersion"))
            .ToDictionaryAsync(x => x.SettingKey, x => x.SettingValue, cancellationToken);
        var sequenceNo = entity.Executions.Count == 0 ? 1 : entity.Executions.Max(x => x.SequenceNo) + 1;
        var snapshot = new VendorDiscoveryExecutionSnapshot
        {
            RequirementName=entity.RequirementName, CostCategory=entity.CostCategory, RequirementDescription=entity.RequirementDescription,
            Quantity=entity.Quantity, ServiceArea=entity.ServiceArea, PreferredBrands=entity.PreferredBrands, ExclusionConditions=entity.ExclusionConditions,
            CandidateCount=entity.CandidateCount, AllowOverseas=entity.AllowOverseas, ProjectId=entity.ProjectId, NaturalLanguageInput=entity.NaturalLanguageInput,
            ParserResultJson=entity.ParserResultJson, FileIds=entity.Files.Select(x=>x.Id).ToList(),
            Specifications=entity.Specifications.OrderBy(x=>x.SortOrder).Select(x=>new VendorDiscoverySpecificationDto{Specification=x.Specification,Type=x.Type,SortOrder=x.SortOrder,IsManuallyModified=x.IsManuallyModified}).ToList()
        };
        var execution = new VendorDiscoveryExecution
        {
            SearchId=id, SequenceNo=sequenceNo, Status="Analyzing", CurrentStage="Prepare", ProgressPercent=1,
            SearchSnapshotJson=JsonSerializer.Serialize(snapshot), SettingsSnapshotJson=JsonSerializer.Serialize(settings),
            DeepSeekModel=executionSettings.GetValueOrDefault("VendorDiscovery.Model") ?? "deepseek-chat", Provider="DeepSeek", ParserStatus="Pending",
            PromptVersion=executionSettings.GetValueOrDefault("VendorDiscovery.PromptVersion") ?? "AGV-P001",
            SystemPromptVersion=executionSettings.GetValueOrDefault("VendorDiscovery.SystemPromptVersion") ?? "AGV-S001",
            CreatedById=userId, CreatedByName=userName, CreatedAt=DateTime.UtcNow, StartedAt=DateTime.UtcNow
        };
        _db.VendorDiscoveryExecutions.Add(execution);
        await _db.SaveChangesAsync(cancellationToken);
        execution.Specifications = entity.Specifications.OrderBy(x=>x.SortOrder).Select(x=>new VendorDiscoverySpecification
        {SearchId=id,ExecutionId=execution.Id,Specification=x.Specification,Type=x.Type,SortOrder=x.SortOrder,IsAgentClassified=x.IsAgentClassified,IsManuallyModified=x.IsManuallyModified}).ToList();
        entity.CurrentExecutionId=execution.Id; entity.DeepSeekModel=execution.DeepSeekModel; entity.PromptVersion=execution.PromptVersion;
        entity.SystemPromptVersion=execution.SystemPromptVersion; entity.SettingsSnapshotJson=execution.SettingsSnapshotJson; entity.Status="Analyzing"; entity.CurrentStage="Prepare";
        entity.ProgressPercent=1; entity.CancelRequested=false; entity.FailureMessage=null; entity.StartedAt=DateTime.UtcNow;
        entity.CompletedAt=null; entity.LastHeartbeatAt=null; entity.HasPartialErrors=false; entity.UpdatedAt=DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return execution.Id;
    }

    public async Task CancelAsync(int id, string userId, bool canManageAll, CancellationToken cancellationToken = default)
    {
        var entity = await _db.VendorDiscoverySearches.Include(x => x.CurrentExecution).FirstOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw new KeyNotFoundException("找不到搜尋案件。");
        if (!canManageAll && entity.CreatedById != userId) throw new UnauthorizedAccessException();
        if (entity.Status != "Analyzing" || entity.CurrentExecution?.Status != "Analyzing") throw new InvalidOperationException("只有分析中的案件可以取消。");
        entity.CancelRequested=true; entity.CurrentExecution.CancelRequested=true; entity.UpdatedAt=DateTime.UtcNow; await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RequestReparseAsync(int executionId, string userId, bool canManageAll, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var execution = await _db.VendorDiscoveryExecutions.Include(x => x.Search).FirstOrDefaultAsync(x => x.Id == executionId, cancellationToken)
            ?? throw new KeyNotFoundException("找不到供應商探索執行紀錄。");
        if (!canManageAll && execution.Search.CreatedById != userId) throw new UnauthorizedAccessException();
        if (execution.ParserStatus != "Failed" || string.IsNullOrWhiteSpace(execution.RawResponse) || execution.HttpStatusCode is not (>= 200 and < 300))
            throw new InvalidOperationException("目前執行沒有可重新解析的成功 Provider Raw Response。");
        if (await _db.VendorDiscoveryExecutions.AnyAsync(x => x.SearchId == execution.SearchId && x.Status == "Analyzing" && x.Id != executionId, cancellationToken))
            throw new InvalidOperationException("目前已有供應商探索正在執行。");
        execution.Status="Analyzing"; execution.CurrentStage="Parse AI Response"; execution.ProgressPercent=50;
        execution.CancelRequested=false; execution.HasPartialErrors=false; execution.FailureMessage=null; execution.ParserStatus="Pending"; execution.ParserError=null;
        execution.CompletedAt=null; execution.LastHeartbeatAt=null;
        execution.Search.CurrentExecutionId=execution.Id; execution.Search.Status="Analyzing"; execution.Search.CurrentStage=execution.CurrentStage;
        execution.Search.ProgressPercent=execution.ProgressPercent; execution.Search.CancelRequested=false; execution.Search.HasPartialErrors=false;
        execution.Search.FailureMessage=null; execution.Search.CompletedAt=null; execution.Search.LastHeartbeatAt=null; execution.Search.UpdatedAt=DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken);
    }

    public async Task UpdateDecisionAsync(int candidateId, string status, string? note, string userId, string userName, CancellationToken cancellationToken = default)
    {
        if (status is not ("Undecided" or "Considering" or "Rejected")) throw new ArgumentException("人工決策狀態無效。");
        var candidate = await _db.VendorDiscoveryCandidates.FindAsync(new object[] { candidateId }, cancellationToken) ?? throw new KeyNotFoundException("找不到候選供應商。");
        var old = candidate.DecisionStatus; candidate.DecisionStatus=status; candidate.DecisionNote=note?.Trim();
        _db.VendorDiscoveryDecisionAudits.Add(new() { CandidateId=candidateId, OldStatus=old, NewStatus=status, ChangedById=userId, ChangedByName=userName, ChangedAt=DateTime.UtcNow, Note=note?.Trim() });
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Vendor>> FindVendorDuplicatesAsync(int candidateId, CancellationToken cancellationToken = default)
    {
        var c = await _db.VendorDiscoveryCandidates.AsNoTracking().SingleAsync(x => x.Id == candidateId, cancellationToken);
        return await _db.Vendors.AsNoTracking().Where(v => v.IsActive &&
            ((!string.IsNullOrEmpty(c.TaxId) && v.TaxIdNumber == c.TaxId) ||
             (!string.IsNullOrEmpty(c.FullName) && v.VendorName == c.FullName) ||
             (!string.IsNullOrEmpty(c.ShortName) && v.ShortName == c.ShortName) ||
             (!string.IsNullOrEmpty(c.WebsiteDomain) && v.Website != null && v.Website.Contains(c.WebsiteDomain))))
            .Take(10).ToListAsync(cancellationToken);
    }

    public async Task LinkVendorAsync(int candidateId, int vendorId, CancellationToken cancellationToken = default)
    {
        var c = await _db.VendorDiscoveryCandidates.FindAsync(new object[] { candidateId }, cancellationToken) ?? throw new KeyNotFoundException("找不到候選供應商。");
        var v = await _db.Vendors.AsNoTracking().SingleOrDefaultAsync(x => x.Id == vendorId && x.IsActive, cancellationToken) ?? throw new KeyNotFoundException("找不到正式廠商。");
        c.ConvertedVendorId=v.Id; c.ConvertedVendorCode=v.VendorCode; c.ConvertedAt=DateTime.UtcNow; await _db.SaveChangesAsync(cancellationToken);
    }

    private static void Apply(VendorDiscoveryEditDto m, VendorDiscoverySearch x)
    {
        x.RequirementName=m.RequirementName.Trim(); x.CostCategory=m.CostCategory?.Trim(); x.RequirementDescription=m.RequirementDescription?.Trim();
        x.Quantity=m.Quantity; x.ServiceArea=m.ServiceArea?.Trim(); x.PreferredBrands=m.PreferredBrands?.Trim(); x.ExclusionConditions=m.ExclusionConditions?.Trim();
        x.CandidateCount=m.CandidateCount; x.AllowOverseas=m.AllowOverseas; x.ProjectId=m.ProjectId; x.NaturalLanguageInput=m.NaturalLanguageInput?.Trim();
        x.ParserResultJson=m.ParserResultJson;
        x.ConfirmedSpecificationJson=JsonSerializer.Serialize(m.Specifications.Where(s=>!string.IsNullOrWhiteSpace(s.Specification)).Select(s=>new{s.Specification,s.Type,s.SortOrder}));
        x.IsParserResultManuallyModified=m.IsParserResultManuallyModified;
    }
    private static List<VendorDiscoverySpecification> BuildSpecifications(VendorDiscoveryEditDto m) => m.Specifications
        .Where(s => !string.IsNullOrWhiteSpace(s.Specification)).Select((s,i) => new VendorDiscoverySpecification
        { Specification=s.Specification.Trim(), Type=s.Type is "Required" or "Normal" or "Bonus" ? s.Type : "Normal", SortOrder=i+1, IsManuallyModified=s.IsManuallyModified }).ToList();
}
