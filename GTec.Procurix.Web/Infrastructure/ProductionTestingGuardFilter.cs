using System.Security.Claims;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Localization;
namespace GTec.Procurix.Web.Infrastructure;
public sealed class ProductionTestingGuardFilter(IWebHostEnvironment environment,IAuditLogService audit,
    ILogger<ProductionTestingGuardFilter> logger,IStringLocalizer<SharedResource> text) : IAsyncActionFilter
{
    private static readonly HashSet<string> HomeTesting = new(StringComparer.OrdinalIgnoreCase)
    { "TestPages","ProcurementEndToEndTest","ProcurementEndToEndLab","GenerateProcurementEndToEndLab","ProcurementEndToEndLabPool","GetProcurementEndToEndLabPoolCount","GetProcurementEndToEndLabPoolList","SetProcurementEndToEndLabPoolEnabled","RandomProcurementEndToEndLab","PreviewProcurementEndToEndLabPdf","AiApiTest","GroupPermissionMatrix","ProjectMemberAccessMatrix","ProjectAuthorizationDiagnostics","ListDatabases","GoogleWorkspaceDomainAuthTest","KtuiTest","Storage","StorageUpload","StorageDelete","StorageDownload" };
    public static bool IsTestingAction(ControllerActionDescriptor a) => a.ControllerName is "AgentApiLab" or "ProjectModuleLab" || (a.ControllerName=="Home"&&HomeTesting.Contains(a.ActionName));
    public async Task OnActionExecutionAsync(ActionExecutingContext context,ActionExecutionDelegate next)
    {
        if(context.ActionDescriptor is not ControllerActionDescriptor action) { await next();return; }
        var testing=IsTestingAction(action);
        if(testing&&!SystemCompleteTestEnvironment.CanView(context.HttpContext.User)) { context.Result=new ForbidResult();return; }
        var providerTest=action.ControllerName=="AiProviders"&&action.ActionName=="Test";
        var mutating=testing&&!HttpMethods.IsGet(context.HttpContext.Request.Method)&&!HttpMethods.IsHead(context.HttpContext.Request.Method);
        var production=SystemCompleteTestEnvironment.IsProduction(environment);
        if(production&&(mutating||providerTest))
        {
            var request=context.HttpContext.Request;
            var confirmed=request.Headers["X-GTec-Production-Confirmed"].ToString()=="true";
            if(!confirmed&&request.HasFormContentType)confirmed=(await request.ReadFormAsync(context.HttpContext.RequestAborted))["ProductionConfirmed"].ToString()=="true";
            if(!confirmed) { context.Result=new ObjectResult(new { ok=false,success=false,code="ProductionConfirmationRequired",message=text["Testing.Production.Confirmation"].Value }){StatusCode=409};return; }
            // Existing controller policy still applies to provider admin tests; test routes also require the top role.
            var user=context.HttpContext.User;
            await audit.AddAsync(new AuditLogCreateDto { Action="ProductionTestingConfirmed",TargetType="TestingAction",TargetName=action.ControllerName+"."+action.ActionName,ActorUserId=user.FindFirstValue(ClaimTypes.NameIdentifier),ActorUserName=user.Identity?.Name,Summary="Explicit production testing confirmation",DataJson=System.Text.Json.JsonSerializer.Serialize(new{action.ControllerName,action.ActionName}) },context.HttpContext.RequestAborted);
            logger.LogWarning("Confirmed production test: {Controller}.{Action}; actor {Actor}",action.ControllerName,action.ActionName,user.FindFirstValue(ClaimTypes.NameIdentifier));
        }
        await next();
    }
}
