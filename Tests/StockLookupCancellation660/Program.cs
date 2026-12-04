using System.Reflection;
using System.Security.Claims;
using GTec.Application.Inventory.Lookup;
using GTec.Procurix.Web.Areas.Inventory.Controllers;
using GTec.Procurix.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

// Pure endpoint/access unit checks: no ASP.NET host, EF provider, database or network requests.
var checks = 0;
void Check(bool ok, string label) { if (!ok) throw new Exception("FAIL: " + label); checks++; Console.WriteLine("PASS: " + label); }
foreach (var kind in new[] { "Item", "Layer", "Bin" })
foreach (var action in new[] { "Suggestions", "Keyword", "Selected" })
{
    var http = new DefaultHttpContext();
    var service = DispatchProxy.Create<IStockLookupService, QueryStub>();
    var itemService = DispatchProxy.Create<IItemLookupService, QueryStub>();
    var stub = (QueryStub)(object)(action == "Suggestions" || kind != "Item" ? (object)service : itemService);
    var controller = new StockLookupController(service, new AuthorizationStub(), null!, itemService) { ControllerContext = new() { HttpContext = http } };
    Task<IActionResult> Invoke(CancellationToken token) => action == "Suggestions"
        ? controller.Suggestions(kind, "八角", null, null, token)
        : controller.DesktopRows(kind, action == "Selected" ? 141 : null, new(Q: "八角"), token);
    using var early = new CancellationTokenSource(); early.Cancel(); http.RequestAborted = early.Token;
    var result = await Invoke(early.Token);
    Check(result is StatusCodeResult { StatusCode: 499 } && stub.Calls == 0, action + " already canceled: no query, 499");
    using var during = new CancellationTokenSource(); http.RequestAborted = during.Token;
    stub.Run = (method, args) => {
        during.Cancel();
        return method.Name == "SuggestAsync" ? Task.FromCanceled<IReadOnlyList<StockSuggestion>>(during.Token)
            : Task.FromCanceled<StockPage<StockCard>>(during.Token);
    };
    result = await Invoke(during.Token);
    Check(result is StatusCodeResult { StatusCode: 499 }, action + " request canceled during query: handled 499");
    http.RequestAborted = CancellationToken.None;
    stub.Run = (method, args) => method.Name == "SuggestAsync"
        ? Task.FromCanceled<IReadOnlyList<StockSuggestion>>(early.Token)
        : Task.FromCanceled<StockPage<StockCard>>(early.Token);
    var unrelated = false;
    try { await Invoke(CancellationToken.None); } catch (OperationCanceledException) { unrelated = true; }
    Check(unrelated, action + " unrelated cancellation propagates");
    var denied = false; stub.Run = (_, _) => throw new UnauthorizedAccessException();
    try { await Invoke(CancellationToken.None); } catch (UnauthorizedAccessException) { denied = true; }
    Check(denied, action + " authorization failure not swallowed");
    stub.Run = (method, args) => method.Name == "SuggestAsync"
        ? Task.FromResult<IReadOnlyList<StockSuggestion>>([new(141, "ELEC-BOX-00006", "八角盒", null)])
        : Task.FromResult(new StockPage<StockCard>([], 0, 1, 20));
    result = await Invoke(CancellationToken.None);
    Check(result is JsonResult, action + " live request returns normal JSON");
    Check(stub.LastMethod == (action == "Suggestions" ? "SuggestAsync" : kind == "Item" ? "ListAsync" : action == "Selected" ? "SearchSelectedAsync" : "SearchAsync"), action + " query branch unchanged");
}
foreach (var allowed in new[] { false, true })
{
    var auth = new AuthorizationStub { Allowed = allowed };
    var http = new DefaultHttpContext();
    var access = new StockLookupAccess(new HttpContextAccessor { HttpContext = http }, auth);
    var denied = false;
    try { await access.RequireAsync(new CancellationToken(true)); } catch (UnauthorizedAccessException) { denied = true; }
    Check(auth.Calls == 1 && denied == !allowed, "Access always authorizes canceled token, allowed=" + allowed);
}
var policy = typeof(StockLookupController).GetCustomAttribute<AuthorizeAttribute>();
Check(policy?.Policy == StockLookupPermissions.Use, "Controller StockLookup.Use policy retained");
Console.WriteLine($"PASS: {checks} endpoint/access unit checks; no DB, host, SQL or browser Posting.");

public class QueryStub : DispatchProxy
{
    public int Calls { get; private set; }
    public string? LastMethod { get; private set; }
    public Func<MethodInfo, object?[]?, object?> Run { get; set; } = (_, _) => throw new Exception("Unexpected query");
    protected override object? Invoke(MethodInfo? method, object?[]? args) { Calls++; LastMethod = method!.Name; return Run(method, args); }
}
public sealed class AuthorizationStub : IAuthorizationService
{
    public bool Allowed { get; set; } = true;
    public int Calls { get; private set; }
    private Task<AuthorizationResult> Result() { Calls++; return Task.FromResult(Allowed ? AuthorizationResult.Success() : AuthorizationResult.Failed()); }
    public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, IEnumerable<IAuthorizationRequirement> requirements) => Result();
    public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, string policyName) => Result();
}
