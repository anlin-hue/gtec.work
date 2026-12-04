using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GTec.Procurix.Web.Infrastructure.Mvc;

/// <summary>
/// 將桌面版 MVC 的 PDF FileResult 統一導向站內 PDF.js Viewer。
/// PDF 本體保存至共用 Storage，Token 中繼資料沿用 FileMaster TEMP，Viewer 的預覽／下載不會再次執行原下載 Action。
/// 僅在使用者已位於 Viewer 並明確要求實體下載時，以 X-GTec-Download=true 略過預覽。
/// PWA 已有自己的 PDF.js Preview；AllowAnonymous 公開分享頁保留公開流程。
/// </summary>
public sealed class PdfPreviewActionFilter : IAsyncActionFilter
{
    private readonly LinkGenerator _linkGenerator;
    private readonly PdfPreviewStore _store;
    private readonly ILogger<PdfPreviewActionFilter> _logger;

    public PdfPreviewActionFilter(LinkGenerator linkGenerator, PdfPreviewStore store, ILogger<PdfPreviewActionFilter> logger)
    {
        _linkGenerator = linkGenerator;
        _store = store;
        _logger = logger;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var executed = await next();
        if (executed.Exception != null || executed.Canceled || executed.Result is not FileResult fileResult)
        {
            return;
        }

        var httpContext = context.HttpContext;
        if (!HttpMethods.IsGet(httpContext.Request.Method)
            || string.Equals(httpContext.Request.Headers["X-GTec-Download"].ToString(), "true", StringComparison.OrdinalIgnoreCase)
            || httpContext.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() != null
            || string.Equals(context.RouteData.Values["area"]?.ToString(), "Pwa", StringComparison.OrdinalIgnoreCase)
            || string.Equals(context.RouteData.Values["controller"]?.ToString(), "PdfViewer", StringComparison.OrdinalIgnoreCase)
            || !IsPdf(fileResult))
        {
            return;
        }

        try
        {
            var ownerUserId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
            var token = await _store.SaveAsync(fileResult, ownerUserId, httpContext.RequestAborted);
            var viewerUrl = _linkGenerator.GetPathByAction(
                httpContext,
                action: "Index",
                controller: "PdfViewer",
                values: new { token });

            if (!string.IsNullOrWhiteSpace(viewerUrl))
            {
                executed.Result = new RedirectResult(viewerUrl);
            }
        }
        catch (NotSupportedException ex)
        {
            // 專案目前實際 PDF 回傳均為 FileContentResult / FileStreamResult。
            // 若未來新增其他 FileResult 類型，先保留既有下載行為，不阻斷使用者。
            _logger.LogWarning(ex, "PDF preview fallback to original FileResult. ResultType: {ResultType}", fileResult.GetType().FullName);
        }
    }

    private static bool IsPdf(FileResult result)
    {
        if (string.Equals(result.ContentType?.Split(';', 2)[0].Trim(), "application/pdf", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return string.Equals(Path.GetExtension(result.FileDownloadName), ".pdf", StringComparison.OrdinalIgnoreCase);
    }
}
