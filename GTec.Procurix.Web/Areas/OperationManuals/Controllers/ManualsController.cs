using GTec.Procurix.Web.Areas.OperationManuals.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Areas.OperationManuals.Controllers;

[Area("OperationManuals")]
[Authorize]
[Route("operation-manuals")]
public sealed class ManualsController : Controller
{
    private readonly IOperationManualContentService _contentService;
    private readonly IOperationManualSearchService _searchService;

    public ManualsController(
        IOperationManualContentService contentService,
        IOperationManualSearchService searchService)
    {
        _contentService = contentService;
        _searchService = searchService;
    }

    [HttpGet("")]
    [HttpGet("basic")]
    public async Task<IActionResult> Basic(CancellationToken cancellationToken)
        => View("Basic", await _contentService.LoadAsync("basic", cancellationToken));

    [HttpGet("projects")]
    public async Task<IActionResult> Projects(CancellationToken cancellationToken)
        => View("Projects", await _contentService.LoadAsync("projects", cancellationToken));

    [HttpGet("documents")]
    public async Task<IActionResult> Documents(CancellationToken cancellationToken)
        => View("Documents", await _contentService.LoadAsync("documents", cancellationToken));

    [HttpGet("iso")]
    public async Task<IActionResult> Iso(CancellationToken cancellationToken)
        => View("Iso", await _contentService.LoadAsync("iso", cancellationToken));

    [HttpGet("assets")]
    public async Task<IActionResult> Assets(CancellationToken cancellationToken)
        => View("Assets", await _contentService.LoadAsync("assets", cancellationToken));

    [HttpGet("search")]
    public async Task<IActionResult> Search(
        [FromQuery] string? q,
        [FromQuery] string? system,
        CancellationToken cancellationToken)
        => View("Search", await _searchService.SearchAsync(q, system, cancellationToken));
}
