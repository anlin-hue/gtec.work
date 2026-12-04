using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Localization;
namespace GTec.Procurix.Web.Infrastructure;
public sealed class AiRuntimeExceptionFilter(IStringLocalizer<SharedResource> text,ILogger<AiRuntimeExceptionFilter> logger) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if(context.Exception is not InvalidOperationException ex||!ex.Message.StartsWith("Ai.Runtime.",StringComparison.Ordinal))return;
        logger.LogWarning("AI runtime rejected action: {Reason}; trace {Trace}",ex.Message,context.HttpContext.TraceIdentifier);
        context.Result=new ObjectResult(new { ok=false,success=false,reason=ex.Message,message=text[ex.Message].Value }) { StatusCode=ex.Message=="Ai.Runtime.Timeout"?504:ex.Message is "Ai.Runtime.HttpError" or "Ai.Runtime.InvalidResponse"?502:503 };
        context.ExceptionHandled=true;
    }
}
