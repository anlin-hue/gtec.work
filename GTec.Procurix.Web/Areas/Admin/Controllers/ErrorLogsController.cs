using GTec.Application.Common.Models;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "Admin.SystemSettings.View")]
[Route("Admin/[controller]/[action]")]
public sealed class ErrorLogsController : Controller
{
    private readonly ApplicationDbContext _db;

    public ErrorLogsController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        ErrorLogListFilterViewModel filter,
        CancellationToken cancellationToken)
    {
        filter.PageIndex = Math.Max(1, filter.PageIndex);
        filter.PageSize = filter.PageSize is 10 or 20 or 50 or 100 ? filter.PageSize : 20;
        filter.SortField = filter.SortField is "OccurredAt" or "Handled" or "ErrorType" or "RequestPath" or "UserName" or "TraceId"
            ? filter.SortField
            : "OccurredAt";
        filter.SortDirection = string.Equals(filter.SortDirection, "asc", StringComparison.OrdinalIgnoreCase)
            ? "asc"
            : "desc";

        var query = _db.ErrorLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            var keyword = filter.Keyword.Trim();
            query = query.Where(x =>
                x.ErrorType.Contains(keyword) ||
                x.Message.Contains(keyword) ||
                (x.TraceId != null && x.TraceId.Contains(keyword)) ||
                (x.RequestPath != null && x.RequestPath.Contains(keyword)) ||
                (x.UserName != null && x.UserName.Contains(keyword)));
        }

        if (filter.Handled.HasValue)
        {
            query = query.Where(x => x.Handled == filter.Handled.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        query = (filter.SortField, filter.SortDirection) switch
        {
            ("Handled", "asc") => query.OrderBy(x => x.Handled).ThenByDescending(x => x.Id),
            ("Handled", _) => query.OrderByDescending(x => x.Handled).ThenByDescending(x => x.Id),
            ("ErrorType", "asc") => query.OrderBy(x => x.ErrorType).ThenByDescending(x => x.Id),
            ("ErrorType", _) => query.OrderByDescending(x => x.ErrorType).ThenByDescending(x => x.Id),
            ("RequestPath", "asc") => query.OrderBy(x => x.RequestPath).ThenByDescending(x => x.Id),
            ("RequestPath", _) => query.OrderByDescending(x => x.RequestPath).ThenByDescending(x => x.Id),
            ("UserName", "asc") => query.OrderBy(x => x.UserName).ThenByDescending(x => x.Id),
            ("UserName", _) => query.OrderByDescending(x => x.UserName).ThenByDescending(x => x.Id),
            ("TraceId", "asc") => query.OrderBy(x => x.TraceId).ThenByDescending(x => x.Id),
            ("TraceId", _) => query.OrderByDescending(x => x.TraceId).ThenByDescending(x => x.Id),
            ("OccurredAt", "asc") => query.OrderBy(x => x.OccurredAt).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id)
        };

        var items = await query
            .Skip((filter.PageIndex - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(x => new ErrorLogListItemViewModel
            {
                Id = x.Id,
                Source = x.Source,
                ErrorType = x.ErrorType,
                Message = x.Message,
                RequestPath = x.RequestPath,
                HttpMethod = x.HttpMethod,
                UserName = x.UserName,
                TraceId = x.TraceId,
                Handled = x.Handled,
                OccurredAt = x.OccurredAt
            })
            .ToListAsync(cancellationToken);

        ViewBag.Filter = filter;
        return View(new PagedResult<ErrorLogListItemViewModel>
        {
            Items = items,
            TotalCount = totalCount,
            PageIndex = filter.PageIndex,
            PageSize = filter.PageSize
        });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var model = await _db.ErrorLogs
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new ErrorLogDetailsViewModel
            {
                Id = x.Id,
                Source = x.Source,
                ErrorType = x.ErrorType,
                Message = x.Message,
                StackTrace = x.StackTrace,
                InnerMessage = x.InnerMessage,
                RequestPath = x.RequestPath,
                HttpMethod = x.HttpMethod,
                UserId = x.UserId,
                UserName = x.UserName,
                IpAddress = x.IpAddress,
                UserAgent = x.UserAgent,
                TraceId = x.TraceId,
                Handled = x.Handled,
                OccurredAt = x.OccurredAt,
                Remark = x.Remark
            })
            .SingleOrDefaultAsync(cancellationToken);

        return model == null ? NotFound() : View(model);
    }
}
