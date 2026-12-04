namespace GTec.Procurix.Web.Areas.Admin.Models;

public sealed class ErrorLogListFilterViewModel
{
    public string? Keyword { get; set; }
    public bool? Handled { get; set; }
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string SortField { get; set; } = "OccurredAt";
    public string SortDirection { get; set; } = "desc";
}

public class ErrorLogListItemViewModel
{
    public int Id { get; set; }
    public string? Source { get; set; }
    public string ErrorType { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? RequestPath { get; set; }
    public string? HttpMethod { get; set; }
    public string? UserName { get; set; }
    public string? TraceId { get; set; }
    public bool Handled { get; set; }
    public DateTime OccurredAt { get; set; }
}

public sealed class ErrorLogDetailsViewModel : ErrorLogListItemViewModel
{
    public string? StackTrace { get; set; }
    public string? InnerMessage { get; set; }
    public string? UserId { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? Remark { get; set; }
}
