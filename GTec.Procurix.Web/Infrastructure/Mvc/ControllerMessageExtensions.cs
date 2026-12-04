using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Infrastructure.Mvc;

public static class ControllerMessageExtensions
{
    private const string DefaultSystemErrorMessage = "系統暫時無法完成此操作，請稍後再試。";
    private const string TechnicalErrorsViewDataKey = "GtecTechnicalErrorDetails";
    private const string TempDataTechnicalErrorKey = "GtecLastErrorTechnicalDetail";
    internal const string HandledExceptionsHttpContextKey = "GtecHandledExceptions";

    private static readonly string[] TechnicalMessageKeywords =
    {
        "System.",
        "Microsoft.",
        "SqlException",
        "DbUpdateException",
        "NullReferenceException",
        "Invalid column name",
        "StackTrace",
        " at ",
        "於 ",
        "constraint",
        "CONSTRAINT",
        "UNIQUE KEY",
        "FOREIGN KEY",
        "REFERENCE constraint",
        "Cannot insert duplicate key",
        "The DELETE statement conflicted",
        "The INSERT statement conflicted",
        "The UPDATE statement conflicted"
    };

    private static readonly Regex[] SensitivePatterns =
    {
        new(@"(?i)(password|pwd)\s*=\s*[^;\s]+", RegexOptions.Compiled),
        new(@"(?i)(access_token|refresh_token|id_token|client_secret)\s*[:=]\s*[^;\s]+", RegexOptions.Compiled),
        new(@"(?i)(authorization\s*[:=]\s*bearer\s+)[A-Za-z0-9._\-+/=]+", RegexOptions.Compiled),
        new(@"(?i)(connection\s*string\s*[:=]).+", RegexOptions.Compiled),
        new(@"(?i)(AccountKey\s*=\s*)[^;\s]+", RegexOptions.Compiled)
    };

    public static void SetSuccessMessage(this Controller controller, string message)
    {
        controller.TempData["SuccessMessage"] = message;
    }

    public static void SetInfoMessage(this Controller controller, string message)
    {
        controller.TempData["InfoMessage"] = message;
    }

    public static void SetWarningMessage(this Controller controller, string message)
    {
        controller.TempData["WarningMessage"] = message;
    }

    public static void SetErrorMessage(this Controller controller, string message)
    {
        controller.TempData["ErrorMessage"] = message;
    }

    public static void SetErrorMessage(this Controller controller, Exception exception, string? fallbackMessage = null)
    {
        var traceId = controller.HttpContext.TraceIdentifier;
        controller.TempData["ErrorMessage"] = AppendTraceId(
            fallbackMessage ?? "系統處理失敗，請查看錯誤訊息。",
            traceId);
        controller.TempData[TempDataTechnicalErrorKey] = exception.ToTechnicalMessage(controller.HttpContext);
        controller.RegisterHandledException(exception);
    }

    public static void AddFormError(this Controller controller, Exception exception, string? fallbackMessage = null)
    {
        var traceId = controller.HttpContext.TraceIdentifier;
        controller.ModelState.AddModelError(
            string.Empty,
            AppendTraceId(fallbackMessage ?? "系統處理失敗，資料未儲存。", traceId));
        controller.AddTechnicalErrorDetail(exception);
    }

    public static string ToUserMessage(this Exception exception, string? fallbackMessage = null)
    {
        var fallback = string.IsNullOrWhiteSpace(fallbackMessage) ? DefaultSystemErrorMessage : fallbackMessage.Trim();

        if (exception is OperationCanceledException)
        {
            return "操作已取消，請重新整理後再試。";
        }

        if (exception is UnauthorizedAccessException)
        {
            return "您沒有權限執行此操作。";
        }

        if (exception is KeyNotFoundException)
        {
            return "找不到指定資料，可能已被刪除或停用。";
        }

        var baseException = exception.GetBaseException();
        if (baseException is SqlException sqlException)
        {
            return ToSqlExceptionMessage(sqlException, fallback);
        }

        if (exception is DbUpdateException)
        {
            return ToDbUpdateExceptionMessage(baseException.Message, fallback);
        }

        if (exception is InvalidOperationException || exception is ArgumentException || exception is NotSupportedException)
        {
            return SanitizeFriendlyMessage(exception.Message, fallback);
        }

        return SanitizeFriendlyMessage(exception.Message, fallback, allowShortPlainMessage: true);
    }

    public static string ToTechnicalMessage(this Exception exception, HttpContext? httpContext = null)
    {
        var traceId = httpContext?.TraceIdentifier;
        var requestPath = httpContext?.Request?.Path.Value;
        var requestMethod = httpContext?.Request?.Method;
        var lines = new List<string>();

        if (!string.IsNullOrWhiteSpace(traceId))
        {
            lines.Add($"TraceId: {traceId}");
        }

        if (!string.IsNullOrWhiteSpace(requestMethod) || !string.IsNullOrWhiteSpace(requestPath))
        {
            lines.Add($"Request: {requestMethod} {requestPath}");
        }

        lines.Add($"Exception: {exception.GetType().FullName}");
        lines.Add($"Message: {SanitizeTechnicalMessage(exception.Message)}");

        var current = exception.InnerException;
        var level = 1;
        while (current != null && level <= 5)
        {
            lines.Add(string.Empty);
            lines.Add($"InnerException {level}: {current.GetType().FullName}");
            lines.Add($"Message: {SanitizeTechnicalMessage(current.Message)}");
            current = current.InnerException;
            level++;
        }

        var baseException = exception.GetBaseException();
        if (!ReferenceEquals(baseException, exception) && !string.Equals(baseException.Message, exception.Message, StringComparison.Ordinal))
        {
            lines.Add(string.Empty);
            lines.Add($"BaseException: {baseException.GetType().FullName}");
            lines.Add($"Message: {SanitizeTechnicalMessage(baseException.Message)}");
        }

        if (!string.IsNullOrWhiteSpace(exception.StackTrace))
        {
            lines.Add(string.Empty);
            lines.Add("StackTrace:");
            lines.Add(SanitizeTechnicalMessage(exception.StackTrace));
        }

        return string.Join(Environment.NewLine, lines.Where(line => line != null));
    }

    public static string? GetLastTechnicalErrorDetail(this ITempDataDictionary tempData)
    {
        return tempData.TryGetValue(TempDataTechnicalErrorKey, out var value)
            ? value?.ToString()
            : null;
    }

    public static void AddTechnicalErrorDetail(this Controller controller, Exception exception)
    {
        var details = controller.ViewData[TechnicalErrorsViewDataKey] as List<string> ?? new List<string>();
        details.Add(exception.ToTechnicalMessage(controller.HttpContext));
        controller.ViewData[TechnicalErrorsViewDataKey] = details;
        controller.RegisterHandledException(exception);
    }

    // Handled AJAX technical failures share the existing request ErrorLog pipeline.
    // Keep the original exception server-side; return only the request trace to UI.
    public static ObjectResult TechnicalError(this Controller controller, Exception exception)
    {
        var context = controller.HttpContext;
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("HandledControllerException");
        logger.LogError(exception, "Handled technical exception. Path: {Path}. TraceId: {TraceId}",
            context.Request.Path.Value, context.TraceIdentifier);
        controller.RegisterHandledException(exception);
        return controller.StatusCode(StatusCodes.Status500InternalServerError, new
        {
            success = false,
            message = $"作業失敗，請稍後重試。錯誤追蹤碼：{context.TraceIdentifier}",
            traceId = context.TraceIdentifier
        });
    }

    private static void RegisterHandledException(this Controller controller, Exception exception)
    {
        var exceptions = controller.HttpContext.Items[HandledExceptionsHttpContextKey] as List<Exception>
            ?? new List<Exception>();

        if (!exceptions.Contains(exception))
        {
            exceptions.Add(exception);
        }

        controller.HttpContext.Items[HandledExceptionsHttpContextKey] = exceptions;
    }

    private static string AppendTraceId(string message, string? traceId)
    {
        if (string.IsNullOrWhiteSpace(traceId))
        {
            return message;
        }

        if (message.Contains(traceId, StringComparison.OrdinalIgnoreCase))
        {
            return message;
        }

        return $"{message}{Environment.NewLine}錯誤代碼：{traceId}";
    }

    private static string SanitizeTechnicalMessage(string? rawMessage)
    {
        var message = rawMessage?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(message))
        {
            return "(no message)";
        }

        foreach (var pattern in SensitivePatterns)
        {
            message = pattern.Replace(message, match => MaskSensitiveMatch(match.Value));
        }

        return message;
    }

    private static string MaskSensitiveMatch(string value)
    {
        var separatorIndex = value.IndexOf('=');
        if (separatorIndex < 0)
        {
            separatorIndex = value.IndexOf(':');
        }

        if (separatorIndex < 0)
        {
            return "[已遮蔽敏感資訊]";
        }

        return value[..(separatorIndex + 1)] + "[已遮蔽]";
    }

    private static string ToSqlExceptionMessage(SqlException exception, string fallback)
    {
        var message = exception.Message;

        if (message.Contains("duplicate key", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("UNIQUE KEY", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("unique index", StringComparison.OrdinalIgnoreCase))
        {
            return "資料代碼或識別資料已存在，請確認後再試。";
        }

        if (message.Contains("REFERENCE constraint", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("FOREIGN KEY", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("conflicted with the REFERENCE", StringComparison.OrdinalIgnoreCase))
        {
            return "此資料已有關聯紀錄，無法完成刪除或停用。";
        }

        if (message.Contains("CHECK constraint", StringComparison.OrdinalIgnoreCase))
        {
            return "資料內容不符合系統限制，請確認欄位格式與數值範圍。";
        }

        if (message.Contains("timeout", StringComparison.OrdinalIgnoreCase))
        {
            return "資料庫回應逾時，請稍後再試。";
        }

        return fallback;
    }

    private static string ToDbUpdateExceptionMessage(string message, string fallback)
    {
        if (message.Contains("duplicate key", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("UNIQUE KEY", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("unique index", StringComparison.OrdinalIgnoreCase))
        {
            return "資料代碼或識別資料已存在，請確認後再試。";
        }

        if (message.Contains("REFERENCE constraint", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("FOREIGN KEY", StringComparison.OrdinalIgnoreCase))
        {
            return "此資料已有關聯紀錄，無法完成刪除或停用。";
        }

        if (message.Contains("CHECK constraint", StringComparison.OrdinalIgnoreCase))
        {
            return "資料內容不符合系統限制，請確認欄位格式與數值範圍。";
        }

        return fallback;
    }

    private static string SanitizeFriendlyMessage(string? rawMessage, string fallback, bool allowShortPlainMessage = false)
    {
        var message = rawMessage?.Trim();
        if (string.IsNullOrWhiteSpace(message))
        {
            return fallback;
        }

        if (message.Length > 300 && !allowShortPlainMessage)
        {
            return fallback;
        }

        if (TechnicalMessageKeywords.Any(keyword => message.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
        {
            return fallback;
        }

        return message;
    }
}
