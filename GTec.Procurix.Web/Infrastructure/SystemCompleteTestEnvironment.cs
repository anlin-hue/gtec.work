using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
namespace GTec.Procurix.Web.Infrastructure;
public static class SystemCompleteTestEnvironment
{
    // Existing project paper-approval/local convenience checks keep their original
    // environment classification. This method grants no testing authorization.
    public static bool IsLocalOrDevelopment(IWebHostEnvironment environment,HttpRequest request) => environment.IsDevelopment()
        || request.Host.Host is "localhost" or "127.0.0.1" or "::1";
    public static bool CanView(ClaimsPrincipal user) => user.Identity?.IsAuthenticated==true && user.IsInRole("SYSTEM_ADMINISTRATOR");
    public static bool CanExecute(ClaimsPrincipal user) => CanView(user);
    // Both deployment scripts use ASPNETCORE_ENVIRONMENT=Production. K_SERVICE
    // distinguishes the known Test service for warning purposes only; never authorization.
    public static bool IsProduction(IWebHostEnvironment environment) => environment.IsProduction()
        && !string.Equals(Environment.GetEnvironmentVariable("K_SERVICE"),"test-procurix-web",StringComparison.OrdinalIgnoreCase);
    public static bool IsAllowed(IWebHostEnvironment environment,HttpRequest request,ClaimsPrincipal user) => CanView(user);
}
