namespace GTec.Domain.Inventory;

// Stable codes only. Display labels are localized resources / cmn.CodeListTranslation.
public static class CaptureCodes
{
    public static readonly IReadOnlyList<string> SessionStatuses = Array.AsReadOnly(new[] { "Collecting", "PendingReview", "Reviewing", "Completed", "Archived" });
    public static readonly IReadOnlyList<string> DraftStatuses = Array.AsReadOnly(new[] { "Draft", "AiProcessing", "AiCompleted", "PendingReview", "Reviewed", "Excluded", "Converted", "Deleted" });
    public static readonly IReadOnlyList<string> Sources = Array.AsReadOnly(new[] { "PwaPhoto", "PwaDirectReceive", "OfficePhotoUpload", "HandwrittenAiImport" });
    public static readonly IReadOnlyList<string> LocationSources = Array.AsReadOnly(new[] { "FormalLocation", "LocationCard", "Note", "None" });
    public static readonly IReadOnlyList<string> PhotoTypes = Array.AsReadOnly(new[] { "ItemPhoto", "LocationCard", "HandwrittenForm", "Other" });
    public static bool SessionEditable(string status) => status is "Collecting" or "PendingReview" or "Reviewing";
    public static bool DraftEditable(string status) => status is "Draft" or "AiCompleted" or "PendingReview";
}

public static class CapturePermissions
{
    // Inventory matches the existing Inventory.Foundation.* namespace.
    public const string Use = "Inventory.Capture.Use";
    public const string ManageAll = "Inventory.Capture.ManageAll";
    public const string DirectReceive = "Inventory.Capture.DirectReceive";
    public const string AiSingle = "Inventory.Capture.AiSingle";
    public const string AiBatch = "Inventory.Capture.AiBatch";
    public const string AiLog = "Inventory.Capture.AiLog";
    public const string Review = "Inventory.Capture.Review";
    public const string Convert = "Inventory.Capture.Convert";
    public const string Restore = "Inventory.Capture.Restore";
    public const string HandwrittenImport = "Inventory.Capture.HandwrittenImport";
    public const string Admin = "Inventory.Capture.Admin";
    public static readonly IReadOnlyList<string> All = Array.AsReadOnly(new[] { Use, ManageAll, DirectReceive, AiSingle, AiBatch, AiLog, Review, Convert, Restore, Admin, HandwrittenImport });
}

public static class CaptureActions
{
    public const string SessionCreated = "Capture.SessionCreated", SessionUpdated = "Capture.SessionUpdated", ResponsibleChanged = "Capture.ResponsibleChanged", PrimaryLocationChanged = "Capture.PrimaryLocationChanged";
    public const string SessionStateChanged = "Capture.SessionStateChanged", SessionCompleted = "Capture.SessionCompleted", SessionReopened = "Capture.SessionReopened", SessionArchived = "Capture.SessionArchived";
    public const string DraftCreated = "Capture.DraftCreated", DraftUpdated = "Capture.DraftUpdated", DraftAssigned = "Capture.DraftAssigned", DraftStateChanged = "Capture.DraftStateChanged";
    public const string DraftExcluded = "Capture.DraftExcluded", DraftRestored = "Capture.DraftRestored", DraftDeleted = "Capture.DraftDeleted", DraftSplit = "Capture.DraftSplit", DraftMerged = "Capture.DraftMerged";
    public const string PhotoRemoved = "Capture.PhotoRemoved", PhotoPrimaryChanged = "Capture.PhotoPrimaryChanged", SortChanged = "Capture.SortChanged", DirectReceiveAttempt = "Capture.DirectReceiveAttempt", LocationChanged = "Capture.LocationChanged", BinChanged = "Capture.BinChanged", ItemChanged = "Capture.ItemChanged";
    public const string PhotoAdded = "Capture.PhotoAdded", LocationCardCreated = "Capture.LocationCardCreated", LocationCardUpdated = "Capture.LocationCardUpdated";
    public const string AiStarted = "Capture.AiStarted";
    public const string AiExecuted = "Capture.AiExecuted", AiSuggestionApplied = "Capture.AiSuggestionApplied", Reviewed = "Capture.Reviewed", ReviewRevoked = "Capture.ReviewRevoked";
    public const string FormalReceiveConverted = "Capture.FormalReceiveConverted", FormalReceiveFailed = "Capture.FormalReceiveFailed", Retry = "Capture.Retry";
}

// Conversion is legal only inside a transactional receipt finalizer.
// Public state APIs cannot set Converted without formal receipt/link persistence.
public static class CaptureTransitions
{
    public static bool DirectReceive(string from) => from is "Draft" or "AiCompleted" or "PendingReview" or "Reviewed";
    public static bool Session(string from, string to) => (from, to) is
        ("Collecting", "PendingReview") or ("PendingReview", "Reviewing") or ("Reviewing", "Completed")
        or ("Completed", "Archived") or ("Completed", "Reviewing");
    public static bool Draft(string from, string to) => (from, to) is
        ("Draft", "AiProcessing") or ("AiProcessing", "AiCompleted") or ("AiCompleted", "PendingReview")
        or ("Draft", "PendingReview") or ("PendingReview", "Reviewed") or ("Reviewed", "PendingReview")
        or ("Reviewed", "Converted");
}
