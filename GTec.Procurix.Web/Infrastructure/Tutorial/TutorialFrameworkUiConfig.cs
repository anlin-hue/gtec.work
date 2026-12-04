namespace GTec.Procurix.Web.Infrastructure.Tutorial;

/// <summary>
/// Module adapter output for the shared Tutorial Framework presentation/runtime layer.
/// The framework owns Coachmark/Hint/Highlight lifecycle; modules only define targets and business routes.
/// </summary>
public sealed class TutorialFrameworkUiConfig
{
    public string ModuleCode { get; init; } = string.Empty;
    public string Area { get; init; } = string.Empty;
    public string Controller { get; init; } = string.Empty;
    public string ActiveContextAction { get; init; } = "ActiveContext";
    public string ValidateAction { get; init; } = "ValidateActive";
    public string SessionAction { get; init; } = "Session";
    public string ExitAction { get; init; } = "ExitInteractive";
    public IReadOnlyDictionary<string, TutorialTargetDefinition> Targets { get; init; }
        = new Dictionary<string, TutorialTargetDefinition>(StringComparer.OrdinalIgnoreCase);
}

public sealed class TutorialTargetDefinition
{
    public string Title { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public IReadOnlyList<TutorialTargetCandidateDefinition> Candidates { get; init; } = Array.Empty<TutorialTargetCandidateDefinition>();
}

/// <summary>
/// One visible DOM candidate for a tutorial action. Optional click behavior lets a module describe
/// progressive disclosure (menu -> menu item -> action) without adding module-specific code to the framework JS.
/// </summary>
public sealed class TutorialTargetCandidateDefinition
{
    public string Selector { get; init; } = string.Empty;
    public string? Title { get; init; }
    public string? Text { get; init; }
    public int RecheckAfterClickMs { get; init; }
    public bool SuppressUntilStepChange { get; init; }
}
