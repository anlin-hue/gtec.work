using GTec.Procurix.Web.Infrastructure.Tutorial;
namespace GTec.Procurix.Web.Areas.AgentTools.Models;

public sealed class VendorDiscoveryTutorialScenarioVm
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty;
    public string Effect { get; set; } = string.Empty;
    public string Flow { get; set; } = string.Empty;
    public string Mode { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public bool IsOfficialLocked { get; set; }
    public int LabSessionCount { get; set; }
    public int OfficialSessionCount { get; set; }
    public int GenerationCount { get; set; }
    public int? LatestInProgressSessionId { get; set; }
    public string? LatestInProgressSessionNo { get; set; }
    public string? LatestInProgressSessionType { get; set; }
}

public sealed class VendorDiscoveryTutorialIndexVm
{
    public IReadOnlyList<VendorDiscoveryTutorialScenarioVm> Scenarios { get; set; } = Array.Empty<VendorDiscoveryTutorialScenarioVm>();
}

public sealed class VendorDiscoveryTutorialSessionVm
{
    public int Id { get; set; }
    public int ScenarioId { get; set; }
    public string ScenarioCode { get; set; } = string.Empty;
    public string ScenarioName { get; set; } = string.Empty;
    public string ScenarioPurpose { get; set; } = string.Empty;
    public string ScenarioEffect { get; set; } = string.Empty;
    public string ScenarioFlow { get; set; } = string.Empty;
    public string SessionNo { get; set; } = string.Empty;
    public string SessionType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int ProgressPercent { get; set; }
    public bool IsLocked { get; set; }
    public int? SearchId { get; set; }
    public string? SearchNo { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public IReadOnlyList<VendorDiscoveryTutorialStepVm> Steps { get; set; } = Array.Empty<VendorDiscoveryTutorialStepVm>();
    public IReadOnlyList<VendorDiscoveryTutorialGenerationVm> Generations { get; set; } = Array.Empty<VendorDiscoveryTutorialGenerationVm>();
    public bool InteractiveEnabled { get; set; }
    public bool IsInteractiveActive { get; set; }
}

public sealed class VendorDiscoveryTutorialSessionListVm
{
    public VendorDiscoveryTutorialScenarioVm Scenario { get; set; } = new();
    public IReadOnlyList<VendorDiscoveryTutorialSessionVm> Sessions { get; set; } = Array.Empty<VendorDiscoveryTutorialSessionVm>();
}

public sealed class VendorDiscoveryTutorialStepVm
{
    public int Id { get; set; }
    public int StepNo { get; set; }
    public string StepCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Instruction { get; set; } = string.Empty;
    public string ExpectedResult { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public IReadOnlyList<VendorDiscoveryTutorialActionVm> Actions { get; set; } = Array.Empty<VendorDiscoveryTutorialActionVm>();
}

public sealed class VendorDiscoveryTutorialActionVm
{
    public int Id { get; set; }
    public int ActionNo { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string? Target { get; set; }
    public string? ExpectedResult { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? ExecutedAt { get; set; }
}

public sealed class VendorDiscoveryTutorialGenerationVm
{
    public int Id { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string SystemVersion { get; set; } = string.Empty;
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public long TotalTokens { get; set; }
    public decimal? EstimatedCostUsd { get; set; }
    public decimal? EstimatedCostTwd { get; set; }
    public long TotalDurationMs { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsEnabled { get; set; }
}

public sealed class VendorDiscoveryTutorialPoolVm
{
    public VendorDiscoveryTutorialScenarioVm Scenario { get; set; } = new();
    public IReadOnlyList<VendorDiscoveryTutorialGenerationVm> Generations { get; set; } = Array.Empty<VendorDiscoveryTutorialGenerationVm>();
}

public sealed class VendorDiscoveryTutorialExecutionContextVm : ITutorialExecutionContext
{
    public bool InteractiveEnabled { get; set; }
    public int SessionId { get; set; }
    public string SessionNo { get; set; } = string.Empty;
    public string SessionType { get; set; } = string.Empty;
    public string SessionStatus { get; set; } = string.Empty;
    public int ProgressPercent { get; set; }
    public int? SearchId { get; set; }
    public string? SearchNo { get; set; }
    public string ScenarioCode { get; set; } = string.Empty;
    public string ScenarioName { get; set; } = string.Empty;
    public int StepId { get; set; }
    public int StepNo { get; set; }
    public string StepCode { get; set; } = string.Empty;
    public string StepTitle { get; set; } = string.Empty;
    public string Instruction { get; set; } = string.Empty;
    public string ExpectedResult { get; set; } = string.Empty;
    public string StepStatus { get; set; } = string.Empty;
}


public sealed class VendorDiscoveryTutorialSearchOptionVm
{
    public int Id { get; set; }
    public string SearchNo { get; set; } = string.Empty;
    public string RequirementName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
    public string DisplayText => $"{SearchNo}｜{RequirementName}";
}
