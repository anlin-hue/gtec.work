using GTec.Procurix.Web.Areas.Inventory.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GTec.Procurix.Web.Areas.Inventory.Controllers;

[Area("Inventory"),Authorize,Route("Inventory/Preview")]
public sealed class PreviewController(IAuthorizationService authorization):Controller
{
    private async Task<WarehouseNavigationState> Navigation(string selected)
    {
        var permissions=new Dictionary<string,bool>();
        foreach(var policy in WarehouseNavigation.Policies)
            permissions[policy]=(await authorization.AuthorizeAsync(User,null,policy)).Succeeded || (policy=="Inventory.Capture.Use" && (await authorization.AuthorizeAsync(User,null,"Inventory.Capture.Admin")).Succeeded);
        return new(){Permissions=permissions,Selected=selected};
    }
    [HttpGet(""),HttpGet("Index")]
    public async Task<IActionResult> Index()
    {
        var model=await Navigation("overview");return model.CanEnter?View(model):Forbid();
    }
    [HttpGet("Feature/{key}")]
    public async Task<IActionResult> Feature(string key)
    {
        var feature=WarehouseNavigation.Find(key);if(feature is null)return NotFound();
        var navigation=await Navigation(key);if(!navigation.CanEnter||!navigation.Allowed(feature))return Forbid();
        if(key=="overview")return RedirectToAction(nameof(Index));
        // Keep bookmarked Feature URLs valid without an intermediate configuration page.
        if(feature.ExistingUrl is not null||feature.SelectBatch)return LocalRedirect(feature.EntryUrl);
        var model=new WarehouseFeatureModel{Feature=feature,Group=WarehouseNavigation.Groups.Single(x=>x.Features.Contains(feature)),Navigation=navigation};
        return View(model);
    }
}
