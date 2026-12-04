using GTec.Application.Documents;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
namespace GTec.Procurix.Web.Areas.Documents.Controllers;
[Area("Documents")]
[Authorize]
[Route("Documents/[controller]/[action]")]
public sealed class TranslationController(DocumentNameTranslationService translation, IAuthorizationService authorization,
    ApplicationDbContext db, IStringLocalizer<SharedResource> text, ILogger<TranslationController> logger) : Controller
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Name(string? source, string module, bool isEdit, int? documentId, int? categoryId, CancellationToken cancellationToken)
    {
        string? policy = module switch
        {
            "Company" => isEdit ? "Documents.Documents.Edit" : "Documents.Documents.Create",
            "IsoDocument" or "IsoForm" or "IsoCategory" => "Iso.Documents.View",
            _ => null
        };
        if (policy == null || !(await authorization.AuthorizeAsync(User, null, policy)).Succeeded) return Forbid();
        var maxLength = module == "IsoCategory" ? 150 : module == "Company" ? 200 : 250;
        if (module == "Company")
        {
            var scope = InternalDocumentManagementScope.FromPrincipal(User);
            if (isEdit)
            {
                var document = await db.InternalDocumentMasters.AsNoTracking().Where(x => x.Id == documentId && x.DeletedAt == null)
                    .Select(x => new { x.DocumentType, x.Category.CategoryCode }).FirstOrDefaultAsync(cancellationToken);
                if (document == null || !scope.CanManage(document.DocumentType, document.CategoryCode)) return Forbid();
            }
            var category = await db.InternalDocumentCategories.AsNoTracking().Where(x => x.Id == categoryId && x.DeletedAt == null && x.IsActive)
                .Select(x => new { x.DocumentType, x.CategoryCode }).FirstOrDefaultAsync(cancellationToken);
            if (category == null || !scope.CanManage(category.DocumentType, category.CategoryCode)) return Forbid();
        }
        source = (source ?? string.Empty).Trim();
        if (source.Length == 0) return BadRequest(new { success = false, message = text["Documents.Translation.SourceRequired"].Value });
        if (source.Length > 250) return BadRequest(new { success = false, message = text["Documents.Translation.Failed"].Value });
        try
        {
            return Json(new { success = true, translation = await translation.TranslateAsync(source, maxLength, cancellationToken) });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Document name translation failed");
            var key = ex is InvalidOperationException && (ex.Message.StartsWith("Documents.Translation.", StringComparison.Ordinal) || ex.Message.StartsWith("Ai.Runtime.", StringComparison.Ordinal)) ? ex.Message : "Documents.Translation.Failed";
            return StatusCode(502, new { success = false, message = text[key].Value });
        }
    }
}
