using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.AgentTools.Models;
using GTec.Procurix.Web.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.AgentTools.Services;

public sealed class VendorDiscoveryTutorialRuntime(
    ApplicationDbContext db,
    IHttpContextAccessor httpContextAccessor,
    IWebHostEnvironment environment,
    IConfiguration configuration)
{
    public const string LegacyActiveSessionCookie = "gtec-vendor-tutorial-session";
    public const string ExecutionSessionCookie = "gtec-vendor-tutorial-execution-session";

    public bool IsInteractiveEnabled
    {
        get
        {
            var storagePrefix = configuration["Storage:EnvironmentPrefix"]?.Trim();
            return environment.IsDevelopment()
                || environment.IsStaging()
                || environment.IsEnvironment("Test")
                || string.Equals(storagePrefix, "test", StringComparison.OrdinalIgnoreCase)
                || string.Equals(storagePrefix, "local", StringComparison.OrdinalIgnoreCase)
                || string.Equals(storagePrefix, "uat", StringComparison.OrdinalIgnoreCase);
        }
    }

    public async Task<VendorDiscoveryTutorialExecutionContextVm?> GetActiveContextAsync(string userId, CancellationToken ct)
    {
        if (!IsInteractiveEnabled || !TryGetActiveSessionId(out var sessionId)) return null;

        var conn = db.Database.GetDbConnection();
        await EnsureOpenAsync(conn, ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT X.[Id],X.[SessionNo],X.[SessionType],X.[Status],X.[ProgressPercent],X.[SearchId],V.[SearchNo],
S.[ScenarioCode],S.[Name],P.[Id],P.[StepNo],P.[StepCode],P.[Title],P.[Instruction],P.[ExpectedResult],P.[Status]
FROM [uat].[TutorialSession] X
LEFT JOIN [agv].[VendorSearch] V ON V.[Id]=X.[SearchId]
OUTER APPLY(
    SELECT TOP(1) SS.[Id],SS.[StepNo],SS.[StepCode],SS.[Title],SS.[Instruction],SS.[ExpectedResult],SS.[Status]
    FROM [uat].[TutorialSessionStep] SS
    WHERE SS.[SessionId]=X.[Id] AND SS.[Status] NOT IN(N'Completed',N'Skipped')
    ORDER BY SS.[StepNo]
) P
LEFT JOIN [uat].[TutorialScenario] S
    ON S.[ModuleCode]=N'VENDOR_DISCOVERY' AND S.[ScenarioCode]=LEFT(P.[StepCode],3)
WHERE X.[Id]=@id AND X.[CreatedByUserId]=@uid;";
        Add(cmd, "@id", sessionId);
        Add(cmd, "@uid", userId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            ClearActiveSession();
            return null;
        }

        var sessionStatus = reader.GetString(3);
        if (string.Equals(sessionStatus, "Completed", StringComparison.OrdinalIgnoreCase) || reader.IsDBNull(9))
        {
            ClearActiveSession();
            return null;
        }

        return new VendorDiscoveryTutorialExecutionContextVm
        {
            SessionId = reader.GetInt32(0),
            SessionNo = reader.GetString(1),
            SessionType = reader.GetString(2),
            SessionStatus = sessionStatus,
            ProgressPercent = reader.GetInt32(4),
            SearchId = reader.IsDBNull(5) ? null : reader.GetInt32(5),
            SearchNo = reader.IsDBNull(6) ? null : reader.GetString(6),
            ScenarioCode = reader.GetString(7),
            ScenarioName = reader.GetString(8),
            StepId = reader.GetInt32(9),
            StepNo = reader.GetInt32(10),
            StepCode = reader.GetString(11),
            StepTitle = reader.GetString(12),
            Instruction = reader.GetString(13),
            ExpectedResult = reader.GetString(14),
            StepStatus = reader.GetString(15),
            InteractiveEnabled = true
        };
    }

    public async Task<VendorDiscoveryTutorialExecutionContextVm?> ActivateAsync(int sessionId, string userId, CancellationToken ct)
    {
        if (!IsInteractiveEnabled) return null;

        var conn = db.Database.GetDbConnection();
        await EnsureOpenAsync(conn, ct);
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = @"UPDATE [uat].[TutorialSessionStep]
SET [Status]=N'InProgress',[StartedAt]=COALESCE([StartedAt],SYSUTCDATETIME()),[UpdatedAt]=SYSUTCDATETIME()
WHERE [Id]=(
    SELECT TOP(1) SS.[Id]
    FROM [uat].[TutorialSessionStep] SS
    INNER JOIN [uat].[TutorialSession] X ON X.[Id]=SS.[SessionId]
    WHERE X.[Id]=@id AND X.[CreatedByUserId]=@uid AND X.[Status]<>N'Completed'
      AND SS.[Status] NOT IN(N'Completed',N'Skipped')
    ORDER BY SS.[StepNo]
);";
            Add(cmd, "@id", sessionId);
            Add(cmd, "@uid", userId);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        SetExecutionSessionCookie(sessionId);
        return await GetContextByIdAsync(sessionId, userId, ct);
    }

    private void SetExecutionSessionCookie(int sessionId)
    {
        var response = httpContextAccessor.HttpContext?.Response;
        if (response == null || response.HasStarted) return;

        // Execution Mode is intentionally a browser-session cookie.
        // The Tutorial Session itself remains persisted in the database and can be resumed later,
        // but normal Vendor Discovery navigation must not reactivate the interactive UI days later.
        response.Cookies.Append(ExecutionSessionCookie, sessionId.ToString(), new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = httpContextAccessor.HttpContext?.Request.IsHttps ?? false
        });

        // Retire the pre-591 persistent cookie so an older 7-day Tutorial activation cannot
        // automatically re-enable Execution Mode after deployment.
        response.Cookies.Delete(LegacyActiveSessionCookie);
    }

    public void ClearActiveSession()
    {
        var response = httpContextAccessor.HttpContext?.Response;
        if (response != null && !response.HasStarted)
        {
            response.Cookies.Delete(ExecutionSessionCookie);
            response.Cookies.Delete(LegacyActiveSessionCookie);
        }
    }

    public async Task RecordAsync(
        string userId,
        string eventName,
        int? searchId = null,
        int? candidateId = null,
        int? executionId = null,
        CancellationToken ct = default)
    {
        if (!IsInteractiveEnabled || !TryGetActiveSessionId(out var sessionId)) return;

        var context = await GetContextByIdAsync(sessionId, userId, ct);
        if (context == null || string.Equals(context.SessionStatus, "Completed", StringComparison.OrdinalIgnoreCase))
        {
            ClearActiveSession();
            return;
        }

        if (context.SearchId.HasValue && searchId.HasValue && context.SearchId.Value != searchId.Value)
            return;

        if (!context.SearchId.HasValue && searchId.HasValue)
        {
            await ExecuteAsync(@"UPDATE [uat].[TutorialSession]
SET [SearchId]=@searchId,[UpdatedAt]=SYSUTCDATETIME()
WHERE [Id]=@sessionId AND [CreatedByUserId]=@uid AND [SearchId] IS NULL;", ct,
                ("@searchId", searchId.Value), ("@sessionId", sessionId), ("@uid", userId));
            context.SearchId = searchId;
            context.SearchNo = await db.VendorDiscoverySearches.AsNoTracking()
                .Where(x => x.Id == searchId.Value)
                .Select(x => x.SearchNo)
                .FirstOrDefaultAsync(ct);
        }

        if (executionId.HasValue && context.SearchId.HasValue)
            await SnapshotGenerationAsync(sessionId, context.SearchId.Value, ct);

        var completed = await EvaluateAsync(context, eventName, searchId, candidateId, executionId, ct);
        if (!completed)
        {
            await ExecuteAsync(@"UPDATE [uat].[TutorialSessionStep]
SET [Status]=CASE WHEN [Status]=N'Pending' THEN N'InProgress' ELSE [Status] END,
    [StartedAt]=COALESCE([StartedAt],SYSUTCDATETIME()),[UpdatedAt]=SYSUTCDATETIME()
WHERE [Id]=@stepId;", ct, ("@stepId", context.StepId));
            return;
        }

        var resultJson = JsonSerializer.Serialize(new
        {
            eventName,
            searchId = context.SearchId ?? searchId,
            candidateId,
            executionId,
            validatedAt = DateTime.UtcNow
        });

        await ExecuteAsync(@"UPDATE [uat].[TutorialSessionStep]
SET [Status]=N'Completed',[StartedAt]=COALESCE([StartedAt],SYSUTCDATETIME()),[CompletedAt]=SYSUTCDATETIME(),
    [ResultJson]=@resultJson,[UpdatedAt]=SYSUTCDATETIME()
WHERE [Id]=@stepId;
UPDATE [uat].[TutorialSessionAction]
SET [Status]=N'Completed',[ResultJson]=@resultJson,[ExecutedAt]=SYSUTCDATETIME()
WHERE [SessionStepId]=@stepId;", ct,
            ("@resultJson", resultJson), ("@stepId", context.StepId));

        await RefreshSessionProgressAsync(sessionId, ct);

        var next = await GetContextByIdAsync(sessionId, userId, ct);
        if (next == null || string.Equals(next.SessionStatus, "Completed", StringComparison.OrdinalIgnoreCase))
        {
            ClearActiveSession();
            return;
        }

        await ExecuteAsync(@"UPDATE [uat].[TutorialSessionStep]
SET [Status]=N'InProgress',[StartedAt]=COALESCE([StartedAt],SYSUTCDATETIME()),[UpdatedAt]=SYSUTCDATETIME()
WHERE [Id]=@stepId AND [Status]=N'Pending';", ct, ("@stepId", next.StepId));
    }

    public async Task<string?> GetExecutionBlockReasonAsync(string userId, int searchId, CancellationToken ct)
    {
        if (!IsInteractiveEnabled || !TryGetActiveSessionId(out var sessionId)) return null;

        var context = await GetContextByIdAsync(sessionId, userId, ct);
        if (context == null || string.Equals(context.SessionStatus, "Completed", StringComparison.OrdinalIgnoreCase))
            return null;

        if (context.SearchId.HasValue && context.SearchId.Value != searchId)
            return $"目前互動教學 Session 綁定的是 {context.SearchNo ?? context.SearchId.Value.ToString()}，不可在其他探索案件啟動 AI 搜尋。";

        if (context.StepCode is "S03-01" or "S03-04" or "S06-04")
            return null;

        return $"目前教學進度為 {context.StepCode} {context.StepTitle}；AI 搜尋只會在 S03 的「開始供應商探索／重新探索」步驟，或 S06 的重新探索步驟開放。";
    }

    public async Task<bool> ValidateCurrentAsync(string userId, CancellationToken ct)
    {
        if (!IsInteractiveEnabled || !TryGetActiveSessionId(out var sessionId)) return false;
        var context = await GetContextByIdAsync(sessionId, userId, ct);
        if (context == null) return false;
        var completed = await EvaluateAsync(context, "ManualValidate", context.SearchId, null, null, ct);
        if (!completed) return false;
        await RecordAsync(userId, "ManualValidate", context.SearchId, null, null, ct);
        return true;
    }

    private async Task<VendorDiscoveryTutorialExecutionContextVm?> GetContextByIdAsync(int sessionId, string userId, CancellationToken ct)
    {
        var conn = db.Database.GetDbConnection();
        await EnsureOpenAsync(conn, ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT X.[Id],X.[SessionNo],X.[SessionType],X.[Status],X.[ProgressPercent],X.[SearchId],V.[SearchNo],
S.[ScenarioCode],S.[Name],P.[Id],P.[StepNo],P.[StepCode],P.[Title],P.[Instruction],P.[ExpectedResult],P.[Status]
FROM [uat].[TutorialSession] X
LEFT JOIN [agv].[VendorSearch] V ON V.[Id]=X.[SearchId]
OUTER APPLY(
    SELECT TOP(1) SS.[Id],SS.[StepNo],SS.[StepCode],SS.[Title],SS.[Instruction],SS.[ExpectedResult],SS.[Status]
    FROM [uat].[TutorialSessionStep] SS
    WHERE SS.[SessionId]=X.[Id] AND SS.[Status] NOT IN(N'Completed',N'Skipped')
    ORDER BY SS.[StepNo]
) P
LEFT JOIN [uat].[TutorialScenario] S
    ON S.[ModuleCode]=N'VENDOR_DISCOVERY' AND S.[ScenarioCode]=LEFT(P.[StepCode],3)
WHERE X.[Id]=@id AND X.[CreatedByUserId]=@uid;";
        Add(cmd, "@id", sessionId);
        Add(cmd, "@uid", userId);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct) || reader.IsDBNull(9)) return null;

        return new VendorDiscoveryTutorialExecutionContextVm
        {
            SessionId = reader.GetInt32(0),
            SessionNo = reader.GetString(1),
            SessionType = reader.GetString(2),
            SessionStatus = reader.GetString(3),
            ProgressPercent = reader.GetInt32(4),
            SearchId = reader.IsDBNull(5) ? null : reader.GetInt32(5),
            SearchNo = reader.IsDBNull(6) ? null : reader.GetString(6),
            ScenarioCode = reader.GetString(7),
            ScenarioName = reader.GetString(8),
            StepId = reader.IsDBNull(9) ? 0 : reader.GetInt32(9),
            StepNo = reader.IsDBNull(10) ? 0 : reader.GetInt32(10),
            StepCode = reader.IsDBNull(11) ? string.Empty : reader.GetString(11),
            StepTitle = reader.IsDBNull(12) ? string.Empty : reader.GetString(12),
            Instruction = reader.IsDBNull(13) ? string.Empty : reader.GetString(13),
            ExpectedResult = reader.IsDBNull(14) ? string.Empty : reader.GetString(14),
            StepStatus = reader.IsDBNull(15) ? string.Empty : reader.GetString(15),
            InteractiveEnabled = true
        };
    }

    private async Task<bool> EvaluateAsync(
        VendorDiscoveryTutorialExecutionContextVm context,
        string eventName,
        int? searchId,
        int? candidateId,
        int? executionId,
        CancellationToken ct)
    {
        var sid = context.SearchId ?? searchId;
        switch (context.StepCode)
        {
            case "S01-01":
                return eventName == "IndexViewed";
            case "S01-02":
                return eventName == "SearchCreated" && sid.HasValue;
            case "S01-03":
                if (!sid.HasValue) return false;
                return await db.VendorDiscoverySearches.AsNoTracking().AnyAsync(x => x.Id == sid.Value
                    && x.RequirementName != "" && x.RequirementName != "未命名需求"
                    && (x.RequirementDescription != null || x.NaturalLanguageInput != null || x.ServiceArea != null || x.CostCategory != null), ct);
            case "S01-04":
                if (!sid.HasValue) return false;
                return eventName is "DraftSaved" or "ManualValidate"
                    && await db.VendorDiscoverySearches.AsNoTracking().AnyAsync(x => x.Id == sid.Value && x.Status == "Draft" && x.SearchNo != "", ct);

            case "S02-01":
                if (!sid.HasValue) return false;
                return await db.VendorDiscoverySearches.AsNoTracking().AnyAsync(x => x.Id == sid.Value
                    && ((x.NaturalLanguageInput != null && x.NaturalLanguageInput != "") || (x.RequirementDescription != null && x.RequirementDescription != "")), ct);
            case "S02-02":
                if (!sid.HasValue) return false;
                return await db.VendorDiscoverySpecifications.AsNoTracking().AnyAsync(x => x.SearchId == sid.Value && x.ExecutionId == null, ct);
            case "S02-03":
                if (!sid.HasValue) return false;
                if (eventName is "DraftSaved" or "PdfUploaded") return true;
                return await db.VendorDiscoveryFiles.AsNoTracking().AnyAsync(x => x.SearchId == sid.Value, ct);
            case "S02-04":
                if (!sid.HasValue) return false;
                return eventName == "ExecutionStarted" || (eventName == "ManualValidate"
                    && await db.VendorDiscoverySpecifications.AsNoTracking().AnyAsync(x => x.SearchId == sid.Value && x.ExecutionId == null, ct));

            case "S03-01":
                return eventName == "ExecutionStarted" && sid.HasValue;
            case "S03-02":
                if (!sid.HasValue) return false;
                return eventName == "DetailsViewed" && await db.VendorDiscoveryExecutions.AsNoTracking().AnyAsync(x => x.SearchId == sid.Value, ct);
            case "S03-03":
                if (!sid.HasValue) return false;
                return eventName is "DetailsViewed" or "ManualValidate"
                    && await db.VendorDiscoveryExecutions.AsNoTracking().AnyAsync(x => x.SearchId == sid.Value && x.Status != "Analyzing" && x.CompletedAt != null, ct);
            case "S03-04":
                if (!sid.HasValue) return false;
                return eventName == "ExecutionStarted" && await db.VendorDiscoveryExecutions.AsNoTracking().CountAsync(x => x.SearchId == sid.Value, ct) >= 2;

            case "S04-01":
                if (!sid.HasValue) return false;
                return eventName == "DetailsViewed" && await db.VendorDiscoveryCandidates.AsNoTracking().AnyAsync(x => x.SearchId == sid.Value, ct);
            case "S04-02":
                return eventName == "CandidateViewed" && candidateId.HasValue;
            case "S04-03":
                if (!candidateId.HasValue) return false;
                return eventName is "CandidateViewed" or "ManualValidate"
                    && (await db.VendorDiscoveryCandidateScores.AsNoTracking().AnyAsync(x => x.CandidateId == candidateId.Value, ct)
                        || await db.VendorDiscoverySpecificationMatches.AsNoTracking().AnyAsync(x => x.CandidateId == candidateId.Value, ct));
            case "S04-04":
                if (!candidateId.HasValue) return false;
                return eventName is "CandidateViewed" or "RegistryLookedUp" or "ManualValidate"
                    && (await db.VendorDiscoveryEvidence.AsNoTracking().AnyAsync(x => x.CandidateId == candidateId.Value, ct)
                        || await db.VendorDiscoveryCandidateRegistrySnapshots.AsNoTracking().AnyAsync(x => x.CandidateId == candidateId.Value, ct));

            case "S05-01":
                if (!candidateId.HasValue) return false;
                return eventName is "RegistryLookedUp" or "RegistryConfirmed" or "ManualValidate"
                    && await db.VendorDiscoveryCandidateRegistrySnapshots.AsNoTracking().AnyAsync(x => x.CandidateId == candidateId.Value, ct);
            case "S05-02":
                if (!candidateId.HasValue) return false;
                return eventName is "DecisionSaved" or "ManualValidate"
                    && await db.VendorDiscoveryDecisionAudits.AsNoTracking().AnyAsync(x => x.CandidateId == candidateId.Value, ct);
            case "S05-03":
                if (!candidateId.HasValue) return eventName == "VendorComparisonOpened";
                return eventName == "VendorComparisonOpened"
                    || await db.VendorDiscoveryCandidates.AsNoTracking().AnyAsync(x => x.Id == candidateId.Value && x.VendorId != null, ct);
            case "S05-04":
                if (!candidateId.HasValue) return false;
                return eventName is "VendorLinked" or "CandidateViewed" or "ManualValidate"
                    && await db.VendorDiscoveryCandidates.AsNoTracking().AnyAsync(x => x.Id == candidateId.Value && (x.VendorId != null || x.ConvertedVendorId != null), ct);

            case "S06-01":
                return eventName == "IndexViewed";
            case "S06-02":
                if (!sid.HasValue) return false;
                return eventName == "DetailsViewed" && await db.VendorDiscoveryExecutions.AsNoTracking().AnyAsync(x => x.SearchId == sid.Value, ct);
            case "S06-03":
                return eventName == "ComparisonExported";
            case "S06-04":
                return eventName is "CloneCreated" or "ExecutionStarted";
            case "S06-05":
                return eventName == "IndexViewed";
            default:
                return false;
        }
    }

    private async Task SnapshotGenerationAsync(int sessionId, int searchId, CancellationToken ct)
    {
        await ExecuteAsync(@"UPDATE G SET
[Provider]=COALESCE(NULLIF(E.[Provider],N''),N'Unknown'),
[Model]=COALESCE(NULLIF(E.[DeepSeekModel],N''),N'Unknown'),
[InputTokens]=COALESCE(L.[InputTokens],E.[InputTokens],0),
[OutputTokens]=COALESCE(L.[OutputTokens],E.[OutputTokens],0),
[TotalTokens]=COALESCE(L.[TotalTokens],COALESCE(E.[InputTokens],0)+COALESCE(E.[OutputTokens],0)),
[EstimatedCostUsd]=COALESCE(L.[TotalCostUsd],E.[TotalApiCost]),
[EstimatedCostTwd]=L.[TotalCostTwd],
[TotalDurationMs]=COALESCE(L.[DurationMs],CASE WHEN E.[CompletedAt] IS NULL THEN 0 ELSE DATEDIFF_BIG(MILLISECOND,E.[StartedAt],E.[CompletedAt]) END),
[Status]=E.[Status]
FROM [uat].[TutorialGeneration] G
INNER JOIN [agv].[VendorSearchExecution] E ON E.[Id]=G.[SourceExecutionId]
OUTER APPLY(SELECT TOP(1) A.[InputTokens],A.[OutputTokens],A.[TotalTokens],A.[TotalCostUsd],A.[TotalCostTwd],A.[DurationMs]
FROM [ai].[AiUsageLog] A WHERE A.[EntityType]=N'VendorDiscoveryExecution' AND A.[EntityId]=CONVERT(nvarchar(128),E.[Id]) ORDER BY A.[CreatedAt] DESC) L
WHERE G.[SessionId]=@sessionId AND E.[SearchId]=@searchId;

INSERT INTO [uat].[TutorialGeneration]([SessionId],[SourceExecutionId],[Provider],[Model],[SystemVersion],[PromptVersion],[InputTokens],[OutputTokens],[TotalTokens],[EstimatedCostUsd],[EstimatedCostTwd],[TotalDurationMs],[Status],[CreatedAt])
SELECT @sessionId,E.[Id],COALESCE(NULLIF(E.[Provider],N''),N'Unknown'),COALESCE(NULLIF(E.[DeepSeekModel],N''),N'Unknown'),@systemVersion,COALESCE(NULLIF(E.[PromptVersion],N''),N'-'),
COALESCE(L.[InputTokens],E.[InputTokens],0),COALESCE(L.[OutputTokens],E.[OutputTokens],0),COALESCE(L.[TotalTokens],COALESCE(E.[InputTokens],0)+COALESCE(E.[OutputTokens],0)),
COALESCE(L.[TotalCostUsd],E.[TotalApiCost]),L.[TotalCostTwd],COALESCE(L.[DurationMs],CASE WHEN E.[CompletedAt] IS NULL THEN 0 ELSE DATEDIFF_BIG(MILLISECOND,E.[StartedAt],E.[CompletedAt]) END),E.[Status],COALESCE(E.[CreatedAt],SYSUTCDATETIME())
FROM [agv].[VendorSearchExecution] E
OUTER APPLY(SELECT TOP(1) A.[InputTokens],A.[OutputTokens],A.[TotalTokens],A.[TotalCostUsd],A.[TotalCostTwd],A.[DurationMs]
FROM [ai].[AiUsageLog] A WHERE A.[EntityType]=N'VendorDiscoveryExecution' AND A.[EntityId]=CONVERT(nvarchar(128),E.[Id]) ORDER BY A.[CreatedAt] DESC) L
WHERE E.[SearchId]=@searchId AND NOT EXISTS(SELECT 1 FROM [uat].[TutorialGeneration] G WHERE G.[SessionId]=@sessionId AND G.[SourceExecutionId]=E.[Id]);", ct,
            ("@sessionId", sessionId), ("@searchId", searchId), ("@systemVersion", SystemVersionReader.Read()));
    }

    private async Task RefreshSessionProgressAsync(int sessionId, CancellationToken ct)
    {
        await ExecuteAsync(@"DECLARE @total int=(SELECT COUNT(1) FROM [uat].[TutorialSessionStep] WHERE [SessionId]=@sessionId);
DECLARE @done int=(SELECT COUNT(1) FROM [uat].[TutorialSessionStep] WHERE [SessionId]=@sessionId AND [Status] IN(N'Completed',N'Skipped'));
UPDATE [uat].[TutorialSession]
SET [ProgressPercent]=CASE WHEN @total=0 THEN 0 ELSE CONVERT(int,ROUND(@done*100.0/@total,0)) END,
[Status]=CASE WHEN @total>0 AND @done=@total THEN N'Completed' ELSE N'InProgress' END,
[CompletedAt]=CASE WHEN @total>0 AND @done=@total THEN COALESCE([CompletedAt],SYSUTCDATETIME()) ELSE NULL END,
[UpdatedAt]=SYSUTCDATETIME()
WHERE [Id]=@sessionId;", ct, ("@sessionId", sessionId));
    }

    private bool TryGetActiveSessionId(out int sessionId)
    {
        sessionId = 0;
        var value = httpContextAccessor.HttpContext?.Request.Cookies[ExecutionSessionCookie];
        return int.TryParse(value, out sessionId) && sessionId > 0;
    }

    private async Task ExecuteAsync(string sql, CancellationToken ct, params (string Name, object? Value)[] parameters)
    {
        var conn = db.Database.GetDbConnection();
        await EnsureOpenAsync(conn, ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var parameter in parameters) Add(cmd, parameter.Name, parameter.Value);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static void Add(DbCommand cmd, string name, object? value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value ?? DBNull.Value;
        cmd.Parameters.Add(p);
    }

    private static async Task EnsureOpenAsync(DbConnection conn, CancellationToken ct)
    {
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync(ct);
    }
}
