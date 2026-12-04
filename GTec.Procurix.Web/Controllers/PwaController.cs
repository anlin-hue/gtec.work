using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Controllers;

/// <summary>
/// GTec Hub PWA 入口。沿用 Intranet 的 ASP.NET Core Identity Cookie 與登入流程。
/// </summary>
[Authorize]
public sealed class PwaController : Controller
{
    /// <summary>
    /// 瀏覽器安裝入口。只提供安裝 GTec Hub 與返回 Intranet。
    /// </summary>
    [HttpGet("/Pwa/Install")]
    public IActionResult Index()
    {
        return Redirect("/Pwa");
    }

    /// <summary>
    /// GTec Hub 安裝後的啟動頁與裝置環境測試頁。
    /// </summary>
    [HttpGet("/Pwa/EnvironmentTest")]
    public IActionResult EnvironmentTest()
    {
        return View();
    }
}
