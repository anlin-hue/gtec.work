using System.Data;
using System.Security.Claims;
using GTec.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GTec.Procurix.Web.Infrastructure;

public static class AiUsageLogWriter
{
    public static async Task WriteAsync(
        ApplicationDbContext db, ClaimsPrincipal user, string provider, string model, string featureCode, string actionName,
        long inputTokens, long outputTokens, long cachedInputTokens, decimal? totalCostUsd, decimal? exchangeRate, decimal? totalCostTwd,
        long durationMs, bool success, string? entityType = null, string? entityId = null, Guid? workspaceId = null,
        int? httpStatusCode = null, string? requestId = null, string? errorMessage = null, CancellationToken cancellationToken = default, bool requireTable = false, bool updateExisting = false)
    {
        var cn = db.Database.GetDbConnection();
        var close = cn.State != ConnectionState.Open;
        if (close) await cn.OpenAsync(cancellationToken);
        try
        {
            await using var cmd = cn.CreateCommand();
            cmd.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
            cmd.CommandText = @"
IF @RequireTable=1 AND OBJECT_ID(N'[ai].[AiUsageLog]', N'U') IS NULL THROW 51655, 'AI usage log prerequisite missing.', 1;
IF OBJECT_ID(N'[ai].[AiUsageLog]', N'U') IS NOT NULL
BEGIN
IF @UpdateExisting=1 AND EXISTS (SELECT 1 FROM [ai].[AiUsageLog] WITH (UPDLOCK,HOLDLOCK) WHERE [FeatureCode]=@FeatureCode AND [ActionName]=@ActionName AND [EntityType]=@EntityType AND [EntityId]=@EntityId)
UPDATE [ai].[AiUsageLog] SET [InputTokens]=@InputTokens,[OutputTokens]=@OutputTokens,[CachedInputTokens]=@CachedInputTokens,[TotalTokens]=@TotalTokens,
[TotalCostUsd]=@TotalCostUsd,[ExchangeRate]=@ExchangeRate,[TotalCostTwd]=@TotalCostTwd,[CompletedAt]=SYSUTCDATETIME(),[DurationMs]=@DurationMs,[Success]=@Success,
[HttpStatusCode]=@HttpStatusCode,[RequestId]=@RequestId,[ErrorMessage]=@ErrorMessage
WHERE [FeatureCode]=@FeatureCode AND [ActionName]=@ActionName AND [EntityType]=@EntityType AND [EntityId]=@EntityId;
ELSE
INSERT INTO [ai].[AiUsageLog]
([Provider],[Model],[FeatureCode],[ActionName],[UserId],[UserName],[EntityType],[EntityId],[WorkspaceId],
 [InputTokens],[OutputTokens],[CachedInputTokens],[TotalTokens],[TotalCostUsd],[ExchangeRate],[TotalCostTwd],
 [StartedAt],[CompletedAt],[DurationMs],[Success],[HttpStatusCode],[RequestId],[ErrorMessage],[CreatedAt])
VALUES
(@Provider,@Model,@FeatureCode,@ActionName,@UserId,@UserName,@EntityType,@EntityId,@WorkspaceId,
 @InputTokens,@OutputTokens,@CachedInputTokens,@TotalTokens,@TotalCostUsd,@ExchangeRate,@TotalCostTwd,
 DATEADD(millisecond,-@DurationMs,SYSUTCDATETIME()),SYSUTCDATETIME(),@DurationMs,@Success,@HttpStatusCode,@RequestId,@ErrorMessage,SYSUTCDATETIME());
END;";
            void Add(string n, object? v) => cmd.Parameters.Add(new SqlParameter(n, v ?? DBNull.Value));
            Add("@UpdateExisting", updateExisting); Add("@RequireTable", requireTable); Add("@Provider", provider); Add("@Model", model); Add("@FeatureCode", featureCode); Add("@ActionName", actionName);
            Add("@UserId", user.FindFirstValue(ClaimTypes.NameIdentifier)); Add("@UserName", user.Identity?.Name);
            Add("@EntityType", entityType); Add("@EntityId", entityId); Add("@WorkspaceId", workspaceId);
            Add("@InputTokens", inputTokens); Add("@OutputTokens", outputTokens); Add("@CachedInputTokens", cachedInputTokens);
            Add("@TotalTokens", inputTokens + outputTokens); Add("@TotalCostUsd", totalCostUsd); Add("@ExchangeRate", exchangeRate); Add("@TotalCostTwd", totalCostTwd);
            Add("@DurationMs", durationMs); Add("@Success", success); Add("@HttpStatusCode", httpStatusCode); Add("@RequestId", requestId);
            Add("@ErrorMessage", string.IsNullOrWhiteSpace(errorMessage) ? null : errorMessage[..Math.Min(errorMessage.Length, 2000)]);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
        finally { if (close) await cn.CloseAsync(); }
    }
}
