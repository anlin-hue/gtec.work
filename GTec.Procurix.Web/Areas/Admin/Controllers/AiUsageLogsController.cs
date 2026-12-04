using System.Data;
using GTec.Application.Common.Models;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "Admin.SystemSettings.View")]
[Route("Admin/[controller]/[action]")]
public sealed class AiUsageLogsController : Controller
{
    private readonly ApplicationDbContext _db;

    public AiUsageLogsController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        AiUsageLogListFilterViewModel filter,
        CancellationToken cancellationToken)
    {
        filter.PageIndex = Math.Max(1, filter.PageIndex);
        filter.PageSize = filter.PageSize is 10 or 20 or 50 or 100 ? filter.PageSize : 20;
        filter.Keyword = string.IsNullOrWhiteSpace(filter.Keyword) ? null : filter.Keyword.Trim();
        filter.Provider = string.IsNullOrWhiteSpace(filter.Provider) ? null : filter.Provider.Trim();
        filter.From = filter.From?.Date;
        filter.To = filter.To?.Date;

        var items = new List<AiUsageLogListItemViewModel>();
        var summary = new AiUsageLogSummaryViewModel();
        var connection = _db.Database.GetDbConnection();
        var closeConnection = connection.State != ConnectionState.Open;

        if (closeConnection)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using (var summaryCommand = connection.CreateCommand())
            {
                summaryCommand.CommandText = @"
SELECT
    COUNT_BIG(1) AS TotalCount,
    COALESCE(SUM(TotalTokens), 0) AS TotalTokens,
    COALESCE(SUM(TotalCostUsd), 0) AS TotalCostUsd,
    COALESCE(SUM(TotalCostTwd), 0) AS TotalCostTwd
FROM ai.AiUsageLog
WHERE (@Keyword IS NULL
       OR UserName LIKE N'%' + @Keyword + N'%'
       OR FeatureCode LIKE N'%' + @Keyword + N'%'
       OR ActionName LIKE N'%' + @Keyword + N'%'
       OR Model LIKE N'%' + @Keyword + N'%'
       OR Provider LIKE N'%' + @Keyword + N'%')
  AND (@Provider IS NULL OR Provider = @Provider)
  AND (@Success IS NULL OR Success = @Success)
  AND (@From IS NULL OR CreatedAt >= @From)
  AND (@To IS NULL OR CreatedAt < DATEADD(day, 1, @To));";

                AddFilterParameters(summaryCommand, filter);

                await using var reader = await summaryCommand.ExecuteReaderAsync(cancellationToken);
                if (await reader.ReadAsync(cancellationToken))
                {
                    summary.TotalCount = checked((int)reader.GetInt64(0));
                    summary.TotalTokens = reader.IsDBNull(1) ? 0 : reader.GetInt64(1);
                    summary.TotalCostUsd = reader.IsDBNull(2) ? 0m : reader.GetDecimal(2);
                    summary.TotalCostTwd = reader.IsDBNull(3) ? 0m : reader.GetDecimal(3);
                }
            }

            var totalPages = Math.Max(1, (int)Math.Ceiling(summary.TotalCount / (double)filter.PageSize));
            filter.PageIndex = Math.Min(filter.PageIndex, totalPages);
            var offset = (filter.PageIndex - 1) * filter.PageSize;

            await using (var listCommand = connection.CreateCommand())
            {
                listCommand.CommandText = @"
SELECT
    Id,
    CreatedAt,
    Provider,
    Model,
    FeatureCode,
    ActionName,
    UserName,
    InputTokens,
    OutputTokens,
    TotalTokens,
    TotalCostUsd,
    TotalCostTwd,
    DurationMs,
    Success
FROM ai.AiUsageLog
WHERE (@Keyword IS NULL
       OR UserName LIKE N'%' + @Keyword + N'%'
       OR FeatureCode LIKE N'%' + @Keyword + N'%'
       OR ActionName LIKE N'%' + @Keyword + N'%'
       OR Model LIKE N'%' + @Keyword + N'%'
       OR Provider LIKE N'%' + @Keyword + N'%')
  AND (@Provider IS NULL OR Provider = @Provider)
  AND (@Success IS NULL OR Success = @Success)
  AND (@From IS NULL OR CreatedAt >= @From)
  AND (@To IS NULL OR CreatedAt < DATEADD(day, 1, @To))
ORDER BY CreatedAt DESC, Id DESC
OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;";

                AddFilterParameters(listCommand, filter);
                listCommand.Parameters.Add(new SqlParameter("@Offset", SqlDbType.Int) { Value = offset });
                listCommand.Parameters.Add(new SqlParameter("@PageSize", SqlDbType.Int) { Value = filter.PageSize });

                await using var reader = await listCommand.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    items.Add(new AiUsageLogListItemViewModel
                    {
                        Id = reader.GetInt64(0),
                        CreatedAt = reader.GetDateTime(1),
                        Provider = reader.GetString(2),
                        Model = reader.GetString(3),
                        FeatureCode = reader.GetString(4),
                        ActionName = reader.GetString(5),
                        UserName = reader.IsDBNull(6) ? null : reader.GetString(6),
                        InputTokens = reader.GetInt64(7),
                        OutputTokens = reader.GetInt64(8),
                        TotalTokens = reader.GetInt64(9),
                        TotalCostUsd = reader.IsDBNull(10) ? null : reader.GetDecimal(10),
                        TotalCostTwd = reader.IsDBNull(11) ? null : reader.GetDecimal(11),
                        DurationMs = reader.GetInt64(12),
                        Success = reader.GetBoolean(13)
                    });
                }
            }
        }
        finally
        {
            if (closeConnection)
            {
                await connection.CloseAsync();
            }
        }

        ViewBag.Filter = filter;
        ViewBag.Summary = summary;

        return View(new PagedResult<AiUsageLogListItemViewModel>
        {
            Items = items,
            TotalCount = summary.TotalCount,
            PageIndex = filter.PageIndex,
            PageSize = filter.PageSize
        });
    }

    private static void AddFilterParameters(
        System.Data.Common.DbCommand command,
        AiUsageLogListFilterViewModel filter)
    {
        command.Parameters.Add(new SqlParameter("@Keyword", SqlDbType.NVarChar, 200)
        {
            Value = (object?)filter.Keyword ?? DBNull.Value
        });
        command.Parameters.Add(new SqlParameter("@Provider", SqlDbType.NVarChar, 40)
        {
            Value = (object?)filter.Provider ?? DBNull.Value
        });
        command.Parameters.Add(new SqlParameter("@Success", SqlDbType.Bit)
        {
            Value = filter.Success.HasValue ? (object)filter.Success.Value : DBNull.Value
        });
        command.Parameters.Add(new SqlParameter("@From", SqlDbType.DateTime2)
        {
            Value = (object?)filter.From ?? DBNull.Value
        });
        command.Parameters.Add(new SqlParameter("@To", SqlDbType.DateTime2)
        {
            Value = (object?)filter.To ?? DBNull.Value
        });
    }
}
