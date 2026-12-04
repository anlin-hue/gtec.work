using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GTec.Procurix.Web.Areas.Admin.Models;

public sealed class NotificationCreateViewModel
{
    [Required, StringLength(200)] public string Title { get; set; } = string.Empty;
    [Required, StringLength(1000)] public string Body { get; set; } = string.Empty;
    public string NotificationType { get; set; } = "General";
    public string AudienceType { get; set; } = "All";
    public string? AudienceValue { get; set; }
    public string? TargetUrl { get; set; } = "/Pwa/Home";
    public bool SendInApp { get; set; } = true;
    public bool SendPush { get; set; } = true;
    public bool SendNow { get; set; } = true;
    public DateTime? ScheduledAt { get; set; }
    public List<SelectListItem> Users { get; set; } = [];
    public List<SelectListItem> Roles { get; set; } = [];
    public List<SelectListItem> Departments { get; set; } = [];
    public List<SelectListItem> PwaTargets { get; set; } = [];
}

public sealed class NotificationListItemViewModel
{
    public long Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string NotificationType { get; set; } = string.Empty;
    public string AudienceType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
    public int RecipientCount { get; set; }
    public int ReadCount { get; set; }
}

public sealed class NotificationIndexViewModel
{
    public IReadOnlyList<NotificationListItemViewModel> Items { get; set; } = [];
    public string? Keyword { get; set; }
    public string? Status { get; set; }
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalCount { get; set; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Math.Max(1, PageSize)));
}
