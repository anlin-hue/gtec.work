namespace GTec.Application.Inventory.Capture;
public sealed class CaptureOfficeFilter
{
    public string? Q { get; set; }
    public int? Session { get; set; }
    public string? SessionStatus { get; set; }
    public string? DraftStatus { get; set; }
    public string? AiStatus { get; set; }
    public string? Responsible { get; set; }
    public string? Source { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int? Location { get; set; }
    public int? Bin { get; set; }
    public bool? Ready { get; set; }
    public bool? Errors { get; set; }
    public bool? Missing { get; set; }
    public bool? Excluded { get; set; }
    public bool? Converted { get; set; }
    public bool Deleted { get; set; }
    public bool Mine { get; set; } = true;
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}
public sealed record CaptureOfficeSelection(int Id, string Version);
public sealed record CaptureOfficeEditRequest(string Version, CaptureDraftEdit Input, bool Confirmed);
public sealed record CaptureOfficeBulk(string Action, IReadOnlyList<CaptureOfficeSelection> Rows, string? Field = null, string? Value = null, string? Reason = null, bool Confirmed = false);
public sealed record CaptureOfficeOperation(IReadOnlyList<CaptureOfficeSelection> Rows, int? TargetId, int Count, Guid OperationId, string Reason);
public sealed record CaptureOfficeSegment(int CardId, string Version, int Start, int? End, int Order, int? LocationId, int? BinId, string? Note, IReadOnlyList<CaptureOfficeSelection> Rows, bool Apply, bool Confirmed = false);
public sealed record CaptureOfficeOutcome(int Id, string Severity, string Code, IReadOnlyList<CaptureIssue>? Issues = null);
public sealed record CaptureOfficePreference(IReadOnlyList<string> Columns, string Sort);
