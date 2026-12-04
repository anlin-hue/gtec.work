namespace GTec.Procurix.Web.Infrastructure.Tutorial;

/// <summary>
/// Presentation contract consumed by the shared interactive Tutorial Framework UI.
/// Business modules may keep their own richer execution context models and implement this interface.
/// </summary>
public interface ITutorialExecutionContext
{
    bool InteractiveEnabled { get; }
    int SessionId { get; }
    string SessionNo { get; }
    string SessionType { get; }
    string SessionStatus { get; }
    int ProgressPercent { get; }
    string ScenarioCode { get; }
    string ScenarioName { get; }
    int StepId { get; }
    int StepNo { get; }
    string StepCode { get; }
    string StepTitle { get; }
    string Instruction { get; }
    string ExpectedResult { get; }
    string StepStatus { get; }
}
