using GTec.Application.Documents;
using GTec.Procurix.Web.Areas.Documents.Models;
using GTec.Procurix.Web.Areas.Documents.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace GTec.Procurix.Web.Areas.Documents.Controllers;

public partial class DocumentsController
{
    [Authorize(Policy = "Documents.Documents.Create")]
    [HttpGet]
    public async Task<IActionResult> BatchSupportUpload(int? parentId, string? returnUrl, CancellationToken cancellationToken)
    {
        if (!GetManagementScope().CanManageRoot(InternalDocumentConstants.SopSupport)) return Forbid();
        var model = new SopSupportBatchModel { ParentId = parentId, ReturnUrl = MainListReturnUrl(returnUrl) };
        try
        {
            if (parentId.HasValue)
            {
                var parent = await _sopBatch.ValidateParentAsync(parentId.Value, User, cancellationToken);
                model.ApplicableVersionId = parent.CurrentVersionId;
                model.ParentToken = _sopBatch.LockParent(parentId.Value, User);
            }
            await LoadBatchOptionsAsync(model, cancellationToken);
            return View(model);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (SopSupportBatchException ex) { TempData["DocumentError"] = _messages.Text(ex.Message); return Redirect(model.ReturnUrl!); }
    }

    [Authorize(Policy = "Documents.Documents.Create")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BatchSupportUpload(SopSupportBatchModel model, CancellationToken cancellationToken)
    {
        if (!GetManagementScope().CanManageRoot(InternalDocumentConstants.SopSupport)) return Forbid();
        model.ReturnUrl = MainListReturnUrl(model.ReturnUrl);
        if (!_sopBatch.MatchesParent(model, User)) return BadRequest(_messages.Text("Documents.SopBatch.ParentLocked"));
        try
        {
            if (!ModelState.IsValid) throw new SopSupportBatchException("Documents.SopBatch.Required");
            await _sopBatch.CreateAsync(model, User, cancellationToken);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (SopSupportBatchException ex)
        {
            ModelState.AddModelError(string.Empty, _messages.Text(ex.Message) + (string.IsNullOrEmpty(ex.Names) ? "" : ": " + ex.Names));
            if (ex.CleanupIncomplete) ModelState.AddModelError(string.Empty, _messages.Text("Documents.SopBatch.CleanupIncomplete"));
            try { await LoadBatchOptionsAsync(model, cancellationToken); }
            catch (UnauthorizedAccessException) { return Forbid(); }
            catch (SopSupportBatchException parentError)
            {
                TempData["DocumentError"] = _messages.Text(parentError.Message)
                    + (ex.CleanupIncomplete ? " " + _messages.Text("Documents.SopBatch.CleanupIncomplete") : "");
                return Redirect(model.ReturnUrl!);
            }
            return View(model);
        }
        // No further writes/queries inside the batch failure scope after commit.
        TempData["DocumentSuccess"] = _messages.Text("Documents.SopBatch.Success");
        return Redirect(QueryHelpers.AddQueryString(model.ReturnUrl!, "expandSop", model.ParentId!.Value.ToString())
            + "#sop-" + model.ParentId.Value);
    }

    private string MainListReturnUrl(string? value)
    {
        var path = Url.Action(nameof(Index), "Documents", new { area = "Documents" })!;
        // Preserve main-list filters/paging only; do not accept unrelated local return destinations.
        if (!string.IsNullOrWhiteSpace(value) && Url.IsLocalUrl(value))
        {
            var uri = new Uri(new Uri("https://local.invalid"), value);
            if (uri.AbsolutePath.Equals(path, StringComparison.OrdinalIgnoreCase))
            {
                var query = QueryHelpers.ParseQuery(uri.Query);
                if (query.TryGetValue("DocumentType", out var type) && type.ToString() == InternalDocumentConstants.Sop)
                {
                    var filtered = query.Where(x => x.Key != "expandSop").ToDictionary(x => x.Key, x => (string?)x.Value.ToString());
                    return QueryHelpers.AddQueryString(path, filtered);
                }
            }
        }
        return Url.Action(nameof(Index), "Documents", new { area = "Documents", DocumentType = InternalDocumentConstants.Sop })!;
    }

    private async Task LoadBatchOptionsAsync(SopSupportBatchModel model, CancellationToken ct)
    {
        ViewBag.SopParents = await _service.GetSopParentOptionsAsync(cancellationToken: ct);
        if (model.ParentId.HasValue)
        {
            ViewBag.BatchParent = await _sopBatch.ValidateParentAsync(model.ParentId.Value, User, ct);
            ViewBag.BatchVersions = await _service.GetSopVersionOptionsAsync(model.ParentId.Value, cancellationToken: ct);
        }
        ViewBag.BatchMaxFileBytes = _sopBatch.MaxFileBytes;
    }
}
