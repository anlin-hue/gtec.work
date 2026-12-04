using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using GTec.Application.AgentTools;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.AgentTools.Models;
using GTec.Procurix.Web.Infrastructure;
using GTec.Procurix.Web.Infrastructure.Pdf;
using GTec.Procurix.Web.Areas.AgentTools.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.AgentTools.Controllers;

[Area("AgentTools")]
[Authorize(Policy = VendorDiscoveryConstants.Permission)]
public sealed class VendorDiscoveryTutorialController(
    ApplicationDbContext db,
    VendorDiscoveryTutorialPdfGenerator tutorialPdfGenerator,
    VendorDiscoveryTutorialRuntime tutorialRuntime,
    VendorDiscoveryTutorialAutoFillService tutorialAutoFill) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
    private string UserName => User.Identity?.Name ?? "使用者";

    [HttpGet("/AgentTools/VendorDiscoveryTutorial")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["VendorDiscoveryTab"] = "TUTORIAL";
        return View(new VendorDiscoveryTutorialIndexVm { Scenarios = await LoadScenariosAsync(ct) });
    }

    [HttpGet("/AgentTools/VendorDiscoveryTutorial/Lab/{scenarioId:int}")]
    public async Task<IActionResult> Lab(int scenarioId, CancellationToken ct)
    {
        var scenario = (await LoadScenariosAsync(ct)).SingleOrDefault(x => x.Id == scenarioId);
        if (scenario is null) return NotFound();
        ViewData["VendorDiscoveryTab"] = "TUTORIAL";
        ViewBag.Scenario = scenario;
        ViewBag.Sessions = await LoadSessionsAsync(scenarioId, "Lab", ct);
        return View(scenario);
    }

    [HttpGet("/AgentTools/VendorDiscoveryTutorial/Official/{scenarioId:int}")]
    public async Task<IActionResult> Official(int scenarioId, CancellationToken ct)
    {
        var scenario = (await LoadScenariosAsync(ct)).SingleOrDefault(x => x.Id == scenarioId);
        if (scenario is null) return NotFound();
        ViewData["VendorDiscoveryTab"] = "TUTORIAL";
        ViewBag.Scenario = scenario;
        ViewBag.Sessions = await LoadSessionsAsync(scenarioId, "Official", ct);
        return View("Lab", scenario);
    }

    [HttpGet("/AgentTools/VendorDiscoveryTutorial/Sessions/{scenarioId:int}")]
    public async Task<IActionResult> Sessions(int scenarioId, CancellationToken ct)
    {
        var scenario = (await LoadScenariosAsync(ct)).SingleOrDefault(x => x.Id == scenarioId);
        if (scenario is null) return NotFound();

        ViewData["VendorDiscoveryTab"] = "TUTORIAL";
        var sessions = await LoadSessionsAsync(scenarioId, null, ct);
        return View(new VendorDiscoveryTutorialSessionListVm
        {
            Scenario = scenario,
            Sessions = sessions
        });
    }


    [HttpGet("/AgentTools/VendorDiscoveryTutorial/SearchAvailable")]
    public async Task<IActionResult> SearchAvailable(string? q, CancellationToken ct)
    {
        var query = db.VendorDiscoverySearches.AsNoTracking()
            .Where(x => x.CreatedById == UserId);

        q = q?.Trim();
        if (!string.IsNullOrWhiteSpace(q))
        {
            query = query.Where(x => x.SearchNo.Contains(q) || x.RequirementName.Contains(q));
        }

        var items = await query
            .OrderByDescending(x => x.UpdatedAt)
            .ThenByDescending(x => x.Id)
            .Take(30)
            .Select(x => new
            {
                x.Id,
                x.SearchNo,
                x.RequirementName,
                x.Status,
                x.UpdatedAt
            })
            .ToListAsync(ct);

        return Json(items);
    }

    [HttpPost("/AgentTools/VendorDiscoveryTutorial/Start")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(int scenarioId, string sessionType, int? searchId, CancellationToken ct)
    {
        sessionType = string.Equals(sessionType, "Official", StringComparison.OrdinalIgnoreCase) ? "Official" : "Lab";
        var requestedScenario = await LoadScenarioRawAsync(scenarioId, ct);
        if (requestedScenario is null || !requestedScenario.Value.Enabled) return NotFound();

        // 589: When a Lab starts from S03+ without an explicitly selected VendorSearch,
        // never mine/reuse an existing business case from the database. The Tutorial Agent acts as
        // the instructor and creates a fresh [自動補齊] S01/S02 prerequisite package instead.
        // An explicitly selected searchId is still respected as the learner's deliberate choice.
        var requestedRank = ScenarioRank(requestedScenario.Value.Code);

        // Official tutorial never auto-completes learning content. S04+ cannot be auto-completed because S03 must be learner-driven;
        // therefore a generated prerequisite package always starts at S03.
        if (sessionType == "Lab" && requestedRank >= 3 && !searchId.HasValue && tutorialAutoFill.IsEnabled)
        {
            var generatedStart = requestedRank == 3
                ? requestedScenario.Value
                : (await LoadScenarioByCodeRawAsync("S03", ct) ?? throw new InvalidOperationException("找不到 S03 教學情境。"));
            var sessionId = await CreateSessionAsync(generatedStart, sessionType, null, ct);
            try
            {
                var autoSearchId = await tutorialAutoFill.CreatePrerequisiteDraftAsync(sessionId, UserId, await ResolveUserDisplayNameAsync(ct), ct);
                await RefreshSessionProgressAsync(sessionId, ct);
                TempData["Success"] = requestedRank == 3
                    ? $"Lab Session 已建立。找不到可承接的前置案件，系統已由 Agent 自動補齊 S01/S02 並建立 [自動補齊] 草稿（案件 ID {autoSearchId}），現在可直接從 S03 開始。"
                    : $"找不到可直接從 {requestedScenario.Value.Code} 承接的案件；系統已自動補齊 S01/S02 並建立 [自動補齊] 草稿（案件 ID {autoSearchId}）。S03 必須由使用者實際操作，因此本 Session 從 S03 開始。";
                return RedirectToAction(nameof(Session), new { id = sessionId });
            }
            catch
            {
                // Prevent an incomplete Session or generated Draft from surviving a failed Agent preparation.
                await tutorialAutoFill.CleanupFailedPreparationAsync(sessionId, UserId, ct);
                await ExecuteAsync("DELETE FROM [uat].[TutorialSession] WHERE [Id]=@sessionId;", ct, ("@sessionId", sessionId));
                throw;
            }
        }

        var start = await ResolveEffectiveStartAsync(requestedScenario.Value, searchId, ct);
        var sessionIdNormal = await CreateSessionAsync(start.Scenario, sessionType, start.SearchId, ct);

        if (!string.Equals(start.Scenario.Code, requestedScenario.Value.Code, StringComparison.OrdinalIgnoreCase))
        {
            TempData["Success"] = $"已檢查前置條件；目前資料不足以直接從 {requestedScenario.Value.Code} 開始，已自動從 {start.Scenario.Code} {start.Scenario.Name} 開始。";
        }
        else
        {
            TempData["Success"] = sessionType == "Official"
                ? $"正式教學 Session 已建立，從 {start.Scenario.Code} 開始並連續承接 S01～S06。"
                : $"Lab Session 已建立，從 {start.Scenario.Code} 開始並連續承接 S01～S06。";
        }

        return RedirectToAction(nameof(Session), new { id = sessionIdNormal });
    }

    [HttpGet("/AgentTools/VendorDiscoveryTutorial/Session/{id:int}")]
    public async Task<IActionResult> Session(int id, CancellationToken ct)
    {
        var model = await LoadSessionAsync(id, ct);
        if (model is null) return NotFound();
        ViewData["VendorDiscoveryTab"] = "TUTORIAL";
        model.InteractiveEnabled = tutorialRuntime.IsInteractiveEnabled;
        var active = await tutorialRuntime.GetActiveContextAsync(UserId, ct);
        model.IsInteractiveActive = active?.SessionId == model.Id;
        return View(model);
    }

    [HttpPost("/AgentTools/VendorDiscoveryTutorial/Execute")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExecuteInteractive(int sessionId, CancellationToken ct)
    {
        if (!tutorialRuntime.IsInteractiveEnabled)
            return BadRequest("互動教學僅在 Local / Test / UAT 環境啟用。");

        var context = await tutorialRuntime.ActivateAsync(sessionId, UserId, ct);
        if (context is null) return NotFound();

        TempData["Success"] = $"互動教學已啟動：{context.StepCode} {context.StepTitle}";
        return LaunchInteractiveStep(context);
    }

    [HttpGet("/AgentTools/VendorDiscoveryTutorial/ActiveContext")]
    public async Task<IActionResult> ActiveContext(CancellationToken ct)
    {
        var active = await tutorialRuntime.GetActiveContextAsync(UserId, ct);
        if (active is null) return NoContent();
        return Json(new
        {
            active.SessionId,
            active.SessionNo,
            active.ProgressPercent,
            active.ScenarioCode,
            active.ScenarioName,
            active.StepNo,
            active.StepCode,
            active.StepTitle,
            active.Instruction,
            active.ExpectedResult
        });
    }

    [HttpPost("/AgentTools/VendorDiscoveryTutorial/ValidateActive")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ValidateActive(string? returnUrl, CancellationToken ct)
    {
        var completed = await tutorialRuntime.ValidateCurrentAsync(UserId, ct);
        TempData[completed ? "Success" : "Error"] = completed
            ? "目前步驟已通過自動驗證。"
            : "目前步驟尚未符合完成條件，請依教學提示完成實際操作。";
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        var active = await tutorialRuntime.GetActiveContextAsync(UserId, ct);
        return active is null ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Session), new { id = active.SessionId });
    }

    [HttpPost("/AgentTools/VendorDiscoveryTutorial/ExitInteractive")]
    [ValidateAntiForgeryToken]
    public IActionResult ExitInteractive(int sessionId)
    {
        tutorialRuntime.ClearActiveSession();
        TempData["Success"] = "已離開互動執行模式，Session 進度仍保留。";
        return RedirectToAction(nameof(Session), new { id = sessionId });
    }

    [HttpPost("/AgentTools/VendorDiscoveryTutorial/Step")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStepStatus(int sessionId, int stepId, string status, CancellationToken ct)
    {
        var allowed = new[] { "Pending", "InProgress", "Completed", "Skipped" };
        if (!allowed.Contains(status, StringComparer.OrdinalIgnoreCase)) return BadRequest();
        var session = await LoadSessionAsync(sessionId, ct);
        if (session is null) return NotFound();
        if (string.Equals(session.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            return BadRequest("已完成的 Session 為唯讀；Lab 如需重新操作請使用「重設 Lab 結果」。");

        await ExecuteAsync(@"UPDATE [uat].[TutorialSessionStep]
SET [Status]=@status,
    [StartedAt]=CASE WHEN @status=N'InProgress' AND [StartedAt] IS NULL THEN SYSUTCDATETIME() ELSE [StartedAt] END,
    [CompletedAt]=CASE WHEN @status IN (N'Completed',N'Skipped') THEN SYSUTCDATETIME() ELSE NULL END,
    [UpdatedAt]=SYSUTCDATETIME()
WHERE [Id]=@stepId AND [SessionId]=@sessionId;", ct,
            ("@status", status), ("@stepId", stepId), ("@sessionId", sessionId));

        await ExecuteAsync("UPDATE [uat].[TutorialSessionAction] SET [Status]=@status,[ExecutedAt]=CASE WHEN @status IN (N'Completed',N'Skipped') THEN SYSUTCDATETIME() ELSE NULL END WHERE [SessionStepId]=@stepId;", ct, ("@status", status), ("@stepId", stepId));

        await RefreshSessionProgressAsync(sessionId, ct);
        return RedirectToAction(nameof(Session), new { id = sessionId });
    }

    [HttpPost("/AgentTools/VendorDiscoveryTutorial/BindSearch")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BindSearch(int sessionId, int searchId, CancellationToken ct)
    {
        // 585: the business entity binding is immutable after Session creation.
        // A different VendorSearch must use a new Session; Lab uses Reset instead of rebinding.
        var session = await LoadSessionAsync(sessionId, ct);
        if (session is null) return NotFound();
        return BadRequest("探索案件關聯建立後不可直接編輯；如需使用其他案件，請建立新的 Session。");
    }

    [HttpPost("/AgentTools/VendorDiscoveryTutorial/ClearLab")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearLab(int sessionId, CancellationToken ct)
    {
        var session = await LoadSessionAsync(sessionId, ct);
        if (session is null) return NotFound();
        if (!string.Equals(session.SessionType, "Lab", StringComparison.OrdinalIgnoreCase) || session.IsLocked)
            return BadRequest("正式教學資料不可清除。");

        var autoFilledSearch = session.SearchId.HasValue
            ? await db.VendorDiscoverySearches.AsNoTracking().AnyAsync(x => x.Id == session.SearchId.Value && x.CreatedByTutorialSessionId == sessionId, ct)
            : false;

        await ExecuteAsync(@"UPDATE [uat].[TutorialSessionAction] SET [Status]=N'Pending',[ResultJson]=NULL,[ExecutedAt]=NULL WHERE [SessionStepId] IN (SELECT [Id] FROM [uat].[TutorialSessionStep] WHERE [SessionId]=@sessionId);
UPDATE [uat].[TutorialSessionStep] SET [Status]=N'Pending',[StartedAt]=NULL,[CompletedAt]=NULL,[ResultJson]=NULL,[UpdatedAt]=SYSUTCDATETIME() WHERE [SessionId]=@sessionId;
UPDATE [uat].[TutorialSession] SET [Status]=N'InProgress',[ProgressPercent]=0,[GeneratedPdfFileId]=NULL,[GeneratedPdfAt]=NULL,[UpdatedAt]=SYSUTCDATETIME() WHERE [Id]=@sessionId;", ct, ("@sessionId", sessionId));

        if (autoFilledSearch && ScenarioRank(session.ScenarioCode) >= 3 && tutorialAutoFill.IsEnabled)
        {
            await tutorialAutoFill.ResetAutoFilledDraftAsync(sessionId, UserId, await ResolveUserDisplayNameAsync(ct), ct);
            TempData["Success"] = "已重設 Lab。原 [自動補齊] 草稿不再沿用，系統已重新由 Agent 建立 S01/S02 前置資料；既有 Execution、Token、費用、耗時與 Generation Audit 仍保留。";
        }
        else
        {
            await RestorePrerequisiteStepsAsync(sessionId, session.ScenarioCode, ct);
            TempData["Success"] = "已重設 Lab 操作結果；既有綁定案件不直接編輯。Token、費用、耗時與 Generation 紀錄均保留。";
        }

        await RefreshSessionProgressAsync(sessionId, ct);
        return RedirectToAction(nameof(Session), new { id = sessionId });
    }

    [HttpGet("/AgentTools/VendorDiscoveryTutorial/Session/{id:int}/pdf")]
    public async Task<IActionResult> SessionPdf(int id, CancellationToken ct)
    {
        var model = await LoadSessionAsync(id, ct);
        if (model is null) return NotFound();
        var bytes = tutorialPdfGenerator.Generate(model);
        return File(bytes, "application/pdf", $"{model.ScenarioCode}-{model.SessionNo}.pdf");
    }

    [HttpPost("/AgentTools/VendorDiscoveryTutorial/Pool/{scenarioId:int}/generation/{generationId:int}/enabled")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetGenerationEnabled(int scenarioId, int generationId, bool enabled, CancellationToken ct)
    {
        await ExecuteAsync(@"UPDATE G SET [IsEnabled]=@enabled FROM [uat].[TutorialGeneration] G INNER JOIN [uat].[TutorialSession] X ON X.[Id]=G.[SessionId] WHERE G.[Id]=@generationId AND X.[ScenarioId]=@scenarioId;", ct, ("@enabled", enabled), ("@generationId", generationId), ("@scenarioId", scenarioId));
        return RedirectToAction(nameof(Pool), new { scenarioId });
    }

    [HttpGet("/AgentTools/VendorDiscoveryTutorial/Pool/{scenarioId:int}")]
    public async Task<IActionResult> Pool(int scenarioId, CancellationToken ct)
    {
        var scenario = (await LoadScenariosAsync(ct)).SingleOrDefault(x => x.Id == scenarioId);
        if (scenario is null) return NotFound();
        ViewData["VendorDiscoveryTab"] = "TUTORIAL";
        var rows = await LoadGenerationsAsync(null, scenarioId, ct);
        return View(new VendorDiscoveryTutorialPoolVm { Scenario = scenario, Generations = rows });
    }

    private IActionResult LaunchInteractiveStep(VendorDiscoveryTutorialExecutionContextVm context)
    {
        var searchId = context.SearchId;
        return context.StepCode switch
        {
            "S01-01" or "S06-01" => RedirectToAction("Index", "VendorDiscovery", new { area = "AgentTools" }),
            "S01-02" => RedirectToAction("Create", "VendorDiscovery", new { area = "AgentTools" }),
            "S01-03" or "S01-04" or "S02-01" or "S02-02" or "S02-03" or "S02-04" => searchId.HasValue
                ? RedirectToAction("Edit", "VendorDiscovery", new { area = "AgentTools", id = searchId.Value })
                : RedirectToAction("Create", "VendorDiscovery", new { area = "AgentTools" }),
            "S03-01" => searchId.HasValue
                ? RedirectToAction("Details", "VendorDiscovery", new { area = "AgentTools", id = searchId.Value })
                : RedirectToAction("Index", "VendorDiscovery", new { area = "AgentTools" }),
            "S03-02" or "S03-03" or "S03-04" or "S04-01" or "S04-02" or "S04-03" or "S04-04" or "S05-01" or "S05-02" or "S05-03" or "S05-04" or "S06-02" or "S06-03" or "S06-04" or "S06-05" => searchId.HasValue
                ? RedirectToAction("Details", "VendorDiscovery", new { area = "AgentTools", id = searchId.Value })
                : RedirectToAction("Index", "VendorDiscovery", new { area = "AgentTools" }),
            _ => RedirectToAction(nameof(Session), new { id = context.SessionId })
        };
    }

    private async Task<IReadOnlyList<VendorDiscoveryTutorialScenarioVm>> LoadScenariosAsync(CancellationToken ct)
    {
        const string sql = @"SELECT S.[Id],S.[ScenarioCode],S.[Name],S.[Purpose],S.[Effect],S.[Flow],S.[Mode],S.[IsEnabled],S.[IsOfficialLocked],
(SELECT COUNT(1) FROM [uat].[TutorialSession] X WHERE X.[ScenarioId]=S.[Id] AND X.[SessionType]=N'Lab') AS LabCount,
(SELECT COUNT(1) FROM [uat].[TutorialSession] X WHERE X.[ScenarioId]=S.[Id] AND X.[SessionType]=N'Official') AS OfficialCount,
(SELECT COUNT(1) FROM [uat].[TutorialGeneration] G INNER JOIN [uat].[TutorialSession] X ON X.[Id]=G.[SessionId] WHERE X.[ScenarioId]=S.[Id]) AS GenerationCount,
LastSession.[Id],LastSession.[SessionNo],LastSession.[SessionType]
FROM [uat].[TutorialScenario] S
OUTER APPLY (
    SELECT TOP(1) X.[Id],X.[SessionNo],X.[SessionType]
    FROM [uat].[TutorialSession] X
    OUTER APPLY (
        SELECT TOP(1) LEFT(SS.[StepCode],3) AS [CurrentScenarioCode]
        FROM [uat].[TutorialSessionStep] SS
        WHERE SS.[SessionId]=X.[Id] AND SS.[Status] NOT IN(N'Completed',N'Skipped')
        ORDER BY SS.[StepNo]
    ) CurrentStep
    WHERE CurrentStep.[CurrentScenarioCode]=S.[ScenarioCode]
      AND X.[Status]=N'InProgress'
      AND X.[CreatedByUserId]=@uid
    ORDER BY X.[UpdatedAt] DESC,X.[CreatedAt] DESC
) LastSession
WHERE S.[ModuleCode]=N'VENDOR_DISCOVERY' ORDER BY S.[SortOrder],S.[ScenarioCode];";
        var result = new List<VendorDiscoveryTutorialScenarioVm>();
        var conn = db.Database.GetDbConnection();
        await EnsureOpenAsync(conn, ct);
        await using var cmd = conn.CreateCommand(); cmd.CommandText = sql; Add(cmd,"@uid",UserId);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(new VendorDiscoveryTutorialScenarioVm
            {
                Id = reader.GetInt32(0), Code = reader.GetString(1), Name = reader.GetString(2), Purpose = reader.GetString(3), Effect = reader.GetString(4),
                Flow = reader.GetString(5), Mode = reader.GetString(6), IsEnabled = reader.GetBoolean(7), IsOfficialLocked = reader.GetBoolean(8),
                LabSessionCount = reader.GetInt32(9), OfficialSessionCount = reader.GetInt32(10), GenerationCount = reader.GetInt32(11),
                LatestInProgressSessionId = reader.IsDBNull(12) ? null : reader.GetInt32(12),
                LatestInProgressSessionNo = reader.IsDBNull(13) ? null : reader.GetString(13),
                LatestInProgressSessionType = reader.IsDBNull(14) ? null : reader.GetString(14)
            });
        }
        return result;
    }

    private async Task<(int Id,string Code,string Name,string DefinitionJson,bool Enabled,bool OfficialLocked)?> LoadScenarioRawAsync(int id, CancellationToken ct)
    {
        var conn = db.Database.GetDbConnection(); await EnsureOpenAsync(conn, ct);
        await using var cmd = conn.CreateCommand(); cmd.CommandText = "SELECT [Id],[ScenarioCode],[Name],[DefinitionJson],[IsEnabled],[IsOfficialLocked] FROM [uat].[TutorialScenario] WHERE [Id]=@id AND [ModuleCode]=N'VENDOR_DISCOVERY';"; Add(cmd,"@id",id);
        await using var r = await cmd.ExecuteReaderAsync(ct); if (!await r.ReadAsync(ct)) return null;
        return (r.GetInt32(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetBoolean(4),r.GetBoolean(5));
    }

    private async Task<int> CreateSessionAsync(
        (int Id,string Code,string Name,string DefinitionJson,bool Enabled,bool OfficialLocked) scenario,
        string type,
        int? searchId,
        CancellationToken ct)
    {
        var allScenarios = new List<(int Id,string Code,string Name,string DefinitionJson,bool Enabled,bool OfficialLocked)>();
        var conn = db.Database.GetDbConnection();
        await EnsureOpenAsync(conn, ct);

        await using (var load = conn.CreateCommand())
        {
            load.CommandText = @"SELECT [Id],[ScenarioCode],[Name],[DefinitionJson],[IsEnabled],[IsOfficialLocked]
FROM [uat].[TutorialScenario]
WHERE [ModuleCode]=N'VENDOR_DISCOVERY' AND [IsEnabled]=1 AND [ScenarioCode] IN(N'S01',N'S02',N'S03',N'S04',N'S05',N'S06')
ORDER BY [SortOrder],[ScenarioCode];";
            await using var reader = await load.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                allScenarios.Add((
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetBoolean(4),
                    reader.GetBoolean(5)));
            }
        }

        if (allScenarios.Count == 0)
            throw new InvalidOperationException("找不到 S01～S06 教學情境定義。");

        var startRank = ScenarioRank(scenario.Code);
        var now = DateTime.UtcNow;
        var no = $"VDT-{now:yyMMddHHmmss}-{Random.Shared.Next(100,999)}";
        var createdByName = await ResolveUserDisplayNameAsync(ct);

        var sessionId = 0;
        await using var tx = await conn.BeginTransactionAsync(ct);
        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"INSERT INTO [uat].[TutorialSession]
([ScenarioId],[SessionNo],[SessionType],[Status],[ProgressPercent],[IsLocked],[SearchId],[CreatedByUserId],[CreatedByName],[CreatedAt],[UpdatedAt])
VALUES(@scenarioId,@no,@type,N'InProgress',0,@locked,@searchId,@uid,@uname,SYSUTCDATETIME(),SYSUTCDATETIME());
SELECT CAST(SCOPE_IDENTITY() AS int);";
            Add(cmd,"@scenarioId",scenario.Id);
            Add(cmd,"@no",no);
            Add(cmd,"@type",type);
            Add(cmd,"@locked",type=="Official" && scenario.OfficialLocked);
            Add(cmd,"@searchId",searchId);
            Add(cmd,"@uid",UserId);
            Add(cmd,"@uname",createdByName);
            sessionId = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));

            var globalStepNo = 0;
            foreach (var scenarioDefinition in allScenarios.OrderBy(x => ScenarioRank(x.Code)))
            {
                var scenarioRank = ScenarioRank(scenarioDefinition.Code);
                var steps = JsonSerializer.Deserialize<List<TutorialDefinitionStep>>(
                    scenarioDefinition.DefinitionJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];

                foreach (var step in steps.OrderBy(x => x.StepNo))
                {
                    globalStepNo++;
                    var inherited = scenarioRank < startRank;
                    var status = inherited ? "Completed" : "Pending";
                    var inheritedResult = inherited
                        ? JsonSerializer.Serialize(new { source = "Prerequisite", scenario = scenarioDefinition.Code, inheritedAt = DateTime.UtcNow })
                        : null;

                    await using var sc = conn.CreateCommand();
                    sc.Transaction = tx;
                    sc.CommandText = @"INSERT INTO [uat].[TutorialSessionStep]
([SessionId],[StepNo],[StepCode],[Title],[Instruction],[ExpectedResult],[Status],[StartedAt],[CompletedAt],[ResultJson],[CreatedAt],[UpdatedAt])
VALUES(@sid,@no,@code,@title,@instruction,@expected,@status,
CASE WHEN @status=N'Completed' THEN SYSUTCDATETIME() ELSE NULL END,
CASE WHEN @status=N'Completed' THEN SYSUTCDATETIME() ELSE NULL END,
@resultJson,SYSUTCDATETIME(),SYSUTCDATETIME());";
                    Add(sc,"@sid",sessionId);
                    Add(sc,"@no",globalStepNo);
                    Add(sc,"@code",step.Code ?? $"{scenarioDefinition.Code}-{step.StepNo:00}");
                    Add(sc,"@title",step.Title ?? string.Empty);
                    Add(sc,"@instruction",step.Instruction ?? string.Empty);
                    Add(sc,"@expected",step.ExpectedResult ?? string.Empty);
                    Add(sc,"@status",status);
                    Add(sc,"@resultJson",inheritedResult);
                    await sc.ExecuteNonQueryAsync(ct);

                    await using var ac = conn.CreateCommand();
                    ac.Transaction = tx;
                    ac.CommandText = @"INSERT INTO [uat].[TutorialSessionAction]
([SessionStepId],[ActionNo],[ActionType],[Target],[ExpectedResult],[Status],[ResultJson],[ExecutedAt],[CreatedAt])
SELECT TOP(1) [Id],1,N'VERIFY_STEP',@target,@expected,@status,@resultJson,
CASE WHEN @status=N'Completed' THEN SYSUTCDATETIME() ELSE NULL END,SYSUTCDATETIME()
FROM [uat].[TutorialSessionStep]
WHERE [SessionId]=@sid AND [StepNo]=@no
ORDER BY [Id] DESC;";
                    Add(ac,"@sid",sessionId);
                    Add(ac,"@no",globalStepNo);
                    Add(ac,"@target",step.Code ?? $"{scenarioDefinition.Code}-{step.StepNo:00}");
                    Add(ac,"@expected",step.ExpectedResult ?? string.Empty);
                    Add(ac,"@status",status);
                    Add(ac,"@resultJson",inheritedResult);
                    await ac.ExecuteNonQueryAsync(ct);
                }
            }

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }

        await RefreshSessionProgressAsync(sessionId, ct);
        if (searchId.HasValue)
            await SnapshotGenerationsAsync(sessionId, searchId.Value, ct);

        return sessionId;
    }

    private async Task<int?> FindCompatibleSearchIdAsync(int requestedRank, CancellationToken ct)
    {
        var query = db.VendorDiscoverySearches.AsNoTracking()
            .Where(x => x.CreatedById == UserId);

        if (requestedRank >= 3)
            query = query.Where(x => (!string.IsNullOrEmpty(x.NaturalLanguageInput) || !string.IsNullOrEmpty(x.RequirementDescription))
                && x.Specifications.Any(s => s.ExecutionId == null));
        if (requestedRank >= 4)
            query = query.Where(x => x.Executions.Any(e => e.CompletedAt != null && e.Status != "Analyzing"));
        if (requestedRank >= 5)
            query = query.Where(x => x.Candidates.Any());
        if (requestedRank >= 6)
            query = query.Where(x => x.Candidates.Any(c => c.DecisionStatus != "Undecided" || c.VendorId != null || c.ConvertedVendorId != null));

        return await query.OrderByDescending(x => x.UpdatedAt).ThenByDescending(x => x.CreatedAt)
            .Select(x => (int?)x.Id).FirstOrDefaultAsync(ct);
    }

    private async Task<((int Id,string Code,string Name,string DefinitionJson,bool Enabled,bool OfficialLocked) Scenario,int? SearchId)> ResolveEffectiveStartAsync(
        (int Id,string Code,string Name,string DefinitionJson,bool Enabled,bool OfficialLocked) requestedScenario,
        int? searchId,
        CancellationToken ct)
    {
        var requestedRank = ScenarioRank(requestedScenario.Code);
        if (requestedRank <= 1)
            return (requestedScenario, null);

        if (!searchId.HasValue)
        {
            var s01 = await LoadScenarioByCodeRawAsync("S01", ct)
                ?? throw new InvalidOperationException("找不到 S01 教學情境。");
            return (s01, null);
        }

        var search = await db.VendorDiscoverySearches.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == searchId.Value && x.CreatedById == UserId, ct);
        if (search is null)
        {
            var s01 = await LoadScenarioByCodeRawAsync("S01", ct)
                ?? throw new InvalidOperationException("找不到 S01 教學情境。");
            return (s01, null);
        }

        var maxStartRank = 2; // Existing draft/search can enter S02.
        var hasRequirement = !string.IsNullOrWhiteSpace(search.NaturalLanguageInput)
            || !string.IsNullOrWhiteSpace(search.RequirementDescription);
        var hasSpecifications = await db.VendorDiscoverySpecifications.AsNoTracking()
            .AnyAsync(x => x.SearchId == search.Id && x.ExecutionId == null, ct);
        if (hasRequirement && hasSpecifications)
            maxStartRank = 3;

        var hasCompletedExecution = await db.VendorDiscoveryExecutions.AsNoTracking()
            .AnyAsync(x => x.SearchId == search.Id && x.CompletedAt != null && x.Status != "Analyzing", ct);
        if (hasCompletedExecution)
            maxStartRank = 4;

        var hasCandidates = await db.VendorDiscoveryCandidates.AsNoTracking()
            .AnyAsync(x => x.SearchId == search.Id, ct);
        if (hasCandidates)
            maxStartRank = 5;

        var hasDecisionOrVendor = await db.VendorDiscoveryCandidates.AsNoTracking()
            .AnyAsync(x => x.SearchId == search.Id
                && (x.DecisionStatus != "Undecided" || x.VendorId != null || x.ConvertedVendorId != null), ct);
        if (hasDecisionOrVendor)
            maxStartRank = 6;

        var effectiveRank = Math.Min(requestedRank, maxStartRank);
        var effectiveCode = $"S{effectiveRank:00}";
        var effectiveScenario = await LoadScenarioByCodeRawAsync(effectiveCode, ct)
            ?? throw new InvalidOperationException($"找不到 {effectiveCode} 教學情境。");

        return (effectiveScenario, search.Id);
    }

    private async Task<(int Id,string Code,string Name,string DefinitionJson,bool Enabled,bool OfficialLocked)?> LoadScenarioByCodeRawAsync(string code, CancellationToken ct)
    {
        var conn = db.Database.GetDbConnection();
        await EnsureOpenAsync(conn, ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT [Id],[ScenarioCode],[Name],[DefinitionJson],[IsEnabled],[IsOfficialLocked]
FROM [uat].[TutorialScenario]
WHERE [ModuleCode]=N'VENDOR_DISCOVERY' AND [ScenarioCode]=@code;";
        Add(cmd,"@code",code);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        return (reader.GetInt32(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),reader.GetBoolean(4),reader.GetBoolean(5));
    }

    private async Task<IReadOnlyList<VendorDiscoveryTutorialSearchOptionVm>> LoadAvailableSearchesAsync(CancellationToken ct)
    {
        return await db.VendorDiscoverySearches.AsNoTracking()
            .Where(x => x.CreatedById == UserId)
            .OrderByDescending(x => x.UpdatedAt)
            .ThenByDescending(x => x.Id)
            .Take(100)
            .Select(x => new VendorDiscoveryTutorialSearchOptionVm
            {
                Id = x.Id,
                SearchNo = x.SearchNo,
                RequirementName = x.RequirementName,
                Status = x.Status,
                UpdatedAt = x.UpdatedAt
            })
            .ToListAsync(ct);
    }

    private static int ScenarioRank(string? code)
    {
        if (!string.IsNullOrWhiteSpace(code)
            && code.Length >= 3
            && int.TryParse(code.AsSpan(1, 2), out var rank))
            return Math.Clamp(rank, 1, 6);
        return 1;
    }

    private async Task RestorePrerequisiteStepsAsync(int sessionId, string startScenarioCode, CancellationToken ct)
    {
        await ExecuteAsync(@"UPDATE [uat].[TutorialSessionStep]
SET [Status]=N'Completed',
    [StartedAt]=COALESCE([StartedAt],SYSUTCDATETIME()),
    [CompletedAt]=COALESCE([CompletedAt],SYSUTCDATETIME()),
    [ResultJson]=COALESCE([ResultJson],N'{""source"":""Prerequisite""}'),
    [UpdatedAt]=SYSUTCDATETIME()
WHERE [SessionId]=@sessionId AND LEFT([StepCode],3)<@startCode;

UPDATE A
SET A.[Status]=N'Completed',
    A.[ResultJson]=COALESCE(A.[ResultJson],N'{""source"":""Prerequisite""}'),
    A.[ExecutedAt]=COALESCE(A.[ExecutedAt],SYSUTCDATETIME())
FROM [uat].[TutorialSessionAction] A
INNER JOIN [uat].[TutorialSessionStep] S ON S.[Id]=A.[SessionStepId]
WHERE S.[SessionId]=@sessionId AND LEFT(S.[StepCode],3)<@startCode;", ct,
            ("@sessionId", sessionId), ("@startCode", startScenarioCode));
    }

    private async Task<IReadOnlyList<VendorDiscoveryTutorialSessionVm>> LoadSessionsAsync(int scenarioId, string? type, CancellationToken ct)
    {
        var list = new List<VendorDiscoveryTutorialSessionVm>();
        var conn=db.Database.GetDbConnection(); await EnsureOpenAsync(conn,ct); await using var cmd=conn.CreateCommand();
        cmd.CommandText=@"SELECT TOP(100) X.[Id],S.[ScenarioCode],S.[Name],X.[SessionNo],X.[SessionType],X.[Status],X.[ProgressPercent],X.[IsLocked],X.[CreatedAt],X.[UpdatedAt],X.[CreatedByName],X.[SearchId],V.[SearchNo]
FROM [uat].[TutorialSession] X
INNER JOIN [uat].[TutorialScenario] S ON S.[Id]=X.[ScenarioId]
LEFT JOIN [agv].[VendorSearch] V ON V.[Id]=X.[SearchId]
WHERE X.[ScenarioId]=@sid AND (@type IS NULL OR X.[SessionType]=@type)
ORDER BY CASE WHEN X.[Status]=N'InProgress' THEN 0 ELSE 1 END, X.[UpdatedAt] DESC, X.[CreatedAt] DESC;";Add(cmd,"@sid",scenarioId);Add(cmd,"@type",type);
        await using var r=await cmd.ExecuteReaderAsync(ct);while(await r.ReadAsync(ct)) list.Add(new(){Id=r.GetInt32(0),ScenarioId=scenarioId,ScenarioCode=r.GetString(1),ScenarioName=r.GetString(2),SessionNo=r.GetString(3),SessionType=r.GetString(4),Status=r.GetString(5),ProgressPercent=r.GetInt32(6),IsLocked=r.GetBoolean(7),CreatedAt=r.GetDateTime(8),UpdatedAt=r.GetDateTime(9),CreatedByName=r.GetString(10),SearchId=r.IsDBNull(11)?null:r.GetInt32(11),SearchNo=r.IsDBNull(12)?null:r.GetString(12)});
        return list;
    }

    private async Task<VendorDiscoveryTutorialSessionVm?> LoadSessionAsync(int id, CancellationToken ct)
    {
        VendorDiscoveryTutorialSessionVm? m=null;
        var conn=db.Database.GetDbConnection(); await EnsureOpenAsync(conn,ct);
        await using(var cmd=conn.CreateCommand())
        {
            cmd.CommandText=@"SELECT X.[Id],X.[ScenarioId],S.[ScenarioCode],S.[Name],S.[Purpose],S.[Effect],S.[Flow],X.[SessionNo],X.[SessionType],X.[Status],X.[ProgressPercent],X.[IsLocked],X.[SearchId],V.[SearchNo],X.[CreatedAt],X.[UpdatedAt],X.[CreatedByName] FROM [uat].[TutorialSession] X INNER JOIN [uat].[TutorialScenario] S ON S.[Id]=X.[ScenarioId] LEFT JOIN [agv].[VendorSearch] V ON V.[Id]=X.[SearchId] WHERE X.[Id]=@id;";Add(cmd,"@id",id);
            await using var r=await cmd.ExecuteReaderAsync(ct);if(await r.ReadAsync(ct)) m=new(){Id=r.GetInt32(0),ScenarioId=r.GetInt32(1),ScenarioCode=r.GetString(2),ScenarioName=r.GetString(3),ScenarioPurpose=r.GetString(4),ScenarioEffect=r.GetString(5),ScenarioFlow=r.GetString(6),SessionNo=r.GetString(7),SessionType=r.GetString(8),Status=r.GetString(9),ProgressPercent=r.GetInt32(10),IsLocked=r.GetBoolean(11),SearchId=r.IsDBNull(12)?null:r.GetInt32(12),SearchNo=r.IsDBNull(13)?null:r.GetString(13),CreatedAt=r.GetDateTime(14),UpdatedAt=r.GetDateTime(15),CreatedByName=r.GetString(16)};
        }
        if(m is null)return null;
        var steps=new List<VendorDiscoveryTutorialStepVm>();
        await using(var cmd=conn.CreateCommand())
        {
            cmd.CommandText="SELECT [Id],[StepNo],[StepCode],[Title],[Instruction],[ExpectedResult],[Status],[StartedAt],[CompletedAt] FROM [uat].[TutorialSessionStep] WHERE [SessionId]=@id ORDER BY [StepNo];";Add(cmd,"@id",id);
            await using var r=await cmd.ExecuteReaderAsync(ct);while(await r.ReadAsync(ct))steps.Add(new(){Id=r.GetInt32(0),StepNo=r.GetInt32(1),StepCode=r.GetString(2),Title=r.GetString(3),Instruction=r.GetString(4),ExpectedResult=r.GetString(5),Status=r.GetString(6),StartedAt=r.IsDBNull(7)?null:r.GetDateTime(7),CompletedAt=r.IsDBNull(8)?null:r.GetDateTime(8)});
        }
        foreach (var step in steps)
        {
            var actions = new List<VendorDiscoveryTutorialActionVm>();
            await using var ac = conn.CreateCommand(); ac.CommandText = "SELECT [Id],[ActionNo],[ActionType],[Target],[ExpectedResult],[Status],[ExecutedAt] FROM [uat].[TutorialSessionAction] WHERE [SessionStepId]=@stepId ORDER BY [ActionNo];"; Add(ac,"@stepId",step.Id);
            await using var ar = await ac.ExecuteReaderAsync(ct); while(await ar.ReadAsync(ct)) actions.Add(new(){Id=ar.GetInt32(0),ActionNo=ar.GetInt32(1),ActionType=ar.GetString(2),Target=ar.IsDBNull(3)?null:ar.GetString(3),ExpectedResult=ar.IsDBNull(4)?null:ar.GetString(4),Status=ar.GetString(5),ExecutedAt=ar.IsDBNull(6)?null:ar.GetDateTime(6)});
            step.Actions = actions;
        }
        m.Steps=steps;m.Generations=await LoadGenerationsAsync(id,null,ct);return m;
    }

    private async Task<IReadOnlyList<VendorDiscoveryTutorialGenerationVm>> LoadGenerationsAsync(int? sessionId,int? scenarioId,CancellationToken ct)
    {
        var list=new List<VendorDiscoveryTutorialGenerationVm>();var conn=db.Database.GetDbConnection();await EnsureOpenAsync(conn,ct);await using var cmd=conn.CreateCommand();
        cmd.CommandText=@"SELECT G.[Id],G.[Provider],G.[Model],G.[SystemVersion],G.[InputTokens],G.[OutputTokens],G.[TotalTokens],G.[EstimatedCostUsd],G.[EstimatedCostTwd],G.[TotalDurationMs],G.[Status],G.[CreatedAt],G.[IsEnabled] FROM [uat].[TutorialGeneration] G INNER JOIN [uat].[TutorialSession] X ON X.[Id]=G.[SessionId] WHERE (@sessionId IS NULL OR G.[SessionId]=@sessionId) AND (@scenarioId IS NULL OR X.[ScenarioId]=@scenarioId) ORDER BY G.[CreatedAt] DESC;";Add(cmd,"@sessionId",sessionId);Add(cmd,"@scenarioId",scenarioId);
        await using var r=await cmd.ExecuteReaderAsync(ct);while(await r.ReadAsync(ct))list.Add(new(){Id=r.GetInt32(0),Provider=r.GetString(1),Model=r.GetString(2),SystemVersion=r.GetString(3),InputTokens=r.GetInt64(4),OutputTokens=r.GetInt64(5),TotalTokens=r.GetInt64(6),EstimatedCostUsd=r.IsDBNull(7)?null:r.GetDecimal(7),EstimatedCostTwd=r.IsDBNull(8)?null:r.GetDecimal(8),TotalDurationMs=r.GetInt64(9),Status=r.GetString(10),CreatedAt=r.GetDateTime(11),IsEnabled=r.GetBoolean(12)});return list;
    }

    private async Task SnapshotGenerationsAsync(int sessionId,int searchId,CancellationToken ct)
    {
        await ExecuteAsync(@"INSERT INTO [uat].[TutorialGeneration]([SessionId],[SourceExecutionId],[Provider],[Model],[SystemVersion],[PromptVersion],[InputTokens],[OutputTokens],[TotalTokens],[EstimatedCostUsd],[EstimatedCostTwd],[TotalDurationMs],[Status],[CreatedAt])
SELECT @sessionId,E.[Id],COALESCE(NULLIF(E.[Provider],N''),N'Unknown'),COALESCE(NULLIF(E.[DeepSeekModel],N''),N'Unknown'),@systemVersion,COALESCE(NULLIF(E.[PromptVersion],N''),N'-'),
COALESCE(L.[InputTokens],E.[InputTokens],0),COALESCE(L.[OutputTokens],E.[OutputTokens],0),COALESCE(L.[TotalTokens],COALESCE(E.[InputTokens],0)+COALESCE(E.[OutputTokens],0)),
COALESCE(L.[TotalCostUsd],E.[TotalApiCost]),L.[TotalCostTwd],COALESCE(L.[DurationMs],CASE WHEN E.[CompletedAt] IS NULL THEN 0 ELSE DATEDIFF_BIG(MILLISECOND,E.[StartedAt],E.[CompletedAt]) END),E.[Status],COALESCE(E.[CreatedAt],SYSUTCDATETIME())
FROM [agv].[VendorSearchExecution] E
OUTER APPLY(SELECT TOP(1) A.[InputTokens],A.[OutputTokens],A.[TotalTokens],A.[TotalCostUsd],A.[TotalCostTwd],A.[DurationMs] FROM [ai].[AiUsageLog] A WHERE A.[EntityType]=N'VendorDiscoveryExecution' AND A.[EntityId]=CONVERT(nvarchar(128),E.[Id]) ORDER BY A.[CreatedAt] DESC) L
WHERE E.[SearchId]=@searchId AND NOT EXISTS(SELECT 1 FROM [uat].[TutorialGeneration] G WHERE G.[SessionId]=@sessionId AND G.[SourceExecutionId]=E.[Id]);",ct,("@sessionId",sessionId),("@searchId",searchId),("@systemVersion",SystemVersionReader.Read()));
    }

    private async Task RefreshSessionProgressAsync(int sessionId,CancellationToken ct)
    {
        await ExecuteAsync(@"DECLARE @total int=(SELECT COUNT(1) FROM [uat].[TutorialSessionStep] WHERE [SessionId]=@sessionId);DECLARE @done int=(SELECT COUNT(1) FROM [uat].[TutorialSessionStep] WHERE [SessionId]=@sessionId AND [Status] IN(N'Completed',N'Skipped'));UPDATE [uat].[TutorialSession] SET [ProgressPercent]=CASE WHEN @total=0 THEN 0 ELSE CONVERT(int,ROUND(@done*100.0/@total,0)) END,[Status]=CASE WHEN @total>0 AND @done=@total THEN N'Completed' ELSE N'InProgress' END,[CompletedAt]=CASE WHEN @total>0 AND @done=@total THEN COALESCE([CompletedAt],SYSUTCDATETIME()) ELSE NULL END,[UpdatedAt]=SYSUTCDATETIME() WHERE [Id]=@sessionId;",ct,("@sessionId",sessionId));
    }

    private async Task<string> ResolveUserDisplayNameAsync(CancellationToken ct)
    {
        var name=await db.UserProfiles.AsNoTracking().Where(x=>x.UserId==UserId).Select(x=>x.DisplayNameOverride ?? (x.Employee != null ? x.Employee.DisplayName : null)).FirstOrDefaultAsync(ct);return string.IsNullOrWhiteSpace(name)?UserName:name;
    }

    private async Task ExecuteAsync(string sql,CancellationToken ct,params (string Name,object? Value)[] ps)
    {var conn=db.Database.GetDbConnection();await EnsureOpenAsync(conn,ct);await using var cmd=conn.CreateCommand();cmd.CommandText=sql;foreach(var p in ps)Add(cmd,p.Name,p.Value);await cmd.ExecuteNonQueryAsync(ct);}
    private static void Add(DbCommand cmd,string name,object? value){var p=cmd.CreateParameter();p.ParameterName=name;p.Value=value??DBNull.Value;cmd.Parameters.Add(p);}    
    private static async Task EnsureOpenAsync(DbConnection conn,CancellationToken ct){if(conn.State!=System.Data.ConnectionState.Open)await conn.OpenAsync(ct);}    
    private sealed class TutorialDefinitionStep{public int StepNo{get;set;}public string? Code{get;set;}public string? Title{get;set;}public string? Instruction{get;set;}public string? ExpectedResult{get;set;}}
}
