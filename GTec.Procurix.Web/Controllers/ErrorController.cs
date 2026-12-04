using System.Diagnostics;
using GTec.Procurix.Web.Models.Error;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Controllers
{
    [AllowAnonymous]
    [Route("Error")]
    public class ErrorController : Controller
    {
        private readonly ILogger<ErrorController> _logger;

        public ErrorController(ILogger<ErrorController> logger)
        {
            _logger = logger;
        }

        [HttpGet("")]
        public IActionResult Index()
        {
            return StatusCodePage(StatusCodes.Status500InternalServerError);
        }

        [HttpGet("{statusCode:int}")]
        public IActionResult StatusCodePage(int statusCode)
        {
            var statusCodePagesFeature = HttpContext.Features.Get<IStatusCodePagesFeature>();
            if (statusCodePagesFeature != null)
            {
                statusCodePagesFeature.Enabled = false;
            }

            var model = BuildModel(statusCode);

            if (statusCode >= StatusCodes.Status500InternalServerError)
            {
                var exceptionFeature = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
                if (exceptionFeature?.Error != null)
                {
                    model.OriginalPath = exceptionFeature.Path;
                    model.TechnicalMessage = exceptionFeature.Error.ToTechnicalMessage(HttpContext);
                    model.ShowTechnicalMessage = false;

                    _logger.LogError(exceptionFeature.Error,
                        "Standard error page rendered. StatusCode: {StatusCode}. OriginalPath: {OriginalPath}. TraceId: {TraceId}",
                        statusCode,
                        exceptionFeature.Path,
                        model.TraceId);
                }
            }
            else
            {
                var statusCodeFeature = HttpContext.Features.Get<IStatusCodeReExecuteFeature>();
                if (statusCodeFeature != null)
                {
                    model.OriginalPath = string.Concat(
                        statusCodeFeature.OriginalPathBase,
                        statusCodeFeature.OriginalPath,
                        statusCodeFeature.OriginalQueryString);
                }
            }

            Response.StatusCode = statusCode;

            var originalPath = model.OriginalPath ?? string.Empty;
            var isPwaRequest = originalPath.StartsWith("/Pwa", StringComparison.OrdinalIgnoreCase)
                || Request.Headers.Referer.ToString().Contains("/Pwa", StringComparison.OrdinalIgnoreCase);

            return View(isPwaRequest ? "Pwa" : "Standard", model);
        }

        private StandardErrorViewModel BuildModel(int statusCode)
        {
            var traceId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;

            var model = new StandardErrorViewModel
            {
                StatusCode = statusCode,
                BadgeText = $"{statusCode} Error",
                TraceId = traceId,
                SecondaryActionUrl = Request.Headers.Referer.ToString(),
                ShowTraceId = statusCode >= StatusCodes.Status500InternalServerError,
                IllustrationPath = "/images/illustrations/05.svg",
                IllustrationDarkPath = "/images/illustrations/05.svg"
            };

            switch (statusCode)
            {
                case StatusCodes.Status400BadRequest:
                    model.Title = "請求資料不正確";
                    model.Message = "系統無法處理目前的請求，請確認輸入資料或重新操作。";
                    model.BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-warning kt-badge-outline";
                    break;

                case StatusCodes.Status401Unauthorized:
                    model.Title = "尚未登入或登入已逾時";
                    model.Message = "請重新登入後再繼續使用系統。";
                    model.PrimaryActionText = "重新登入";
                    model.PrimaryActionUrl = "/Identity/Account/Login";
                    model.BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-info kt-badge-outline";
                    break;

                case StatusCodes.Status403Forbidden:
                    model.Title = "沒有權限執行此操作";
                    model.Message = "您的帳號目前沒有存取此頁面或執行此操作的權限。";
                    model.BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-destructive kt-badge-outline";
                    break;

                case StatusCodes.Status404NotFound:
                    model.Title = "找不到頁面";
                    model.Message = "您要查看的頁面不存在、已移除，或目前無法存取。";
                    model.BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-primary kt-badge-outline";
                    break;

                case StatusCodes.Status405MethodNotAllowed:
                    model.Title = "操作方式不允許";
                    model.Message = "目前頁面不支援這個操作方式，請返回上一頁後重新操作。";
                    model.BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-warning kt-badge-outline";
                    break;

                case StatusCodes.Status409Conflict:
                    model.Title = "資料狀態發生衝突";
                    model.Message = "目前資料已被其他操作更新，請重新整理頁面後再試一次。";
                    model.BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-warning kt-badge-outline";
                    break;

                case StatusCodes.Status500InternalServerError:
                    model.Title = "系統暫時無法完成此操作";
                    model.Message = "系統發生未預期錯誤，請稍後再試；若問題持續發生，請將錯誤代碼提供給資訊人員判讀。";
                    model.BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-destructive kt-badge-outline";
                    break;

                case StatusCodes.Status502BadGateway:
                    model.Title = "上游服務暫時無法回應";
                    model.Message = "系統目前無法取得必要服務的回應，請稍後再試。";
                    model.BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-warning kt-badge-outline";
                    break;

                case StatusCodes.Status503ServiceUnavailable:
                    model.Title = "系統暫時無法使用";
                    model.Message = "服務目前無法回應，請稍後再試。";
                    model.BadgeClass = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-warning kt-badge-outline";
                    break;

                default:
                    model.Title = "系統無法完成此操作";
                    model.Message = "請重新整理頁面或返回首頁後再試一次。";
                    model.BadgeClass = statusCode >= StatusCodes.Status500InternalServerError
                        ? "kt-badge kt-badge-sm gtec-icon-badge kt-badge-destructive kt-badge-outline"
                        : "kt-badge kt-badge-sm gtec-icon-badge kt-badge-warning kt-badge-outline";
                    break;
            }

            return model;
        }
    }
}
