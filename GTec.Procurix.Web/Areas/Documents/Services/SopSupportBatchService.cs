using System.Data;
using System.Security.Claims;
using GTec.Application.Common.Interfaces;
using GTec.Application.Common.Models;
using GTec.Application.Documents;
using GTec.Application.Documents.Dtos;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Infrastructure.Persistence;
using GTec.Procurix.Web.Areas.Documents.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GTec.Procurix.Web.Areas.Documents.Services;

public sealed class SopSupportBatchException : Exception
{
    public SopSupportBatchException(string key, string? names = null, Exception? inner = null) : base(key, inner) => Names = names;
    public string? Names { get; }
    public bool CleanupIncomplete { get; set; }
}

// Command orchestration only: no batch entity, number generator or alternate version flow.
public sealed class SopSupportBatchService
{
    private readonly ApplicationDbContext _db;
    private readonly IInternalDocumentService _documents;
    private readonly IInternalDocumentVersionService _versions;
    private readonly IInternalDocumentAccessService _access;
    private readonly IFileStorageAppService _storage;
    private readonly IAuthorizationService _authorization;
    private readonly IAuditLogService _audit;
    private readonly IDataProtector _protector;
    private readonly ILogger<SopSupportBatchService> _logger;
    public long MaxFileBytes { get; }

    public SopSupportBatchService(ApplicationDbContext db, IInternalDocumentService documents,
        IInternalDocumentVersionService versions, IInternalDocumentAccessService access, IFileStorageAppService storage,
        IAuthorizationService authorization, IAuditLogService audit, IDataProtectionProvider protection,
        IOptions<FormOptions> formOptions, ILogger<SopSupportBatchService> logger)
    {
        _db = db; _documents = documents; _versions = versions; _access = access; _storage = storage;
        _authorization = authorization; _audit = audit; _logger = logger;
        _protector = protection.CreateProtector("GTec.Documents.SopSupportBatch.Parent.659");
        // Same multipart per-file limit as existing single upload; no new upload policy.
        MaxFileBytes = formOptions.Value.MultipartBodyLengthLimit;
    }

    public string LockParent(int id, ClaimsPrincipal user)
        => _protector.Protect(id + "|" + user.FindFirstValue(ClaimTypes.NameIdentifier));

    public bool MatchesParent(SopSupportBatchModel model, ClaimsPrincipal user)
    {
        try { return !string.IsNullOrEmpty(model.ParentToken) && _protector.Unprotect(model.ParentToken)
            == model.ParentId + "|" + user.FindFirstValue(ClaimTypes.NameIdentifier); }
        catch { return false; }
    }

    public async Task<InternalDocumentDto> ValidateParentAsync(int id, ClaimsPrincipal user, CancellationToken ct)
    {
        if (!(await _authorization.AuthorizeAsync(user, null, "Documents.Documents.Create")).Succeeded
            || !InternalDocumentManagementScope.FromPrincipal(user).CanManageRoot(InternalDocumentConstants.SopSupport))
            throw new UnauthorizedAccessException();
        var parent = await _documents.GetByIdAsync(id, ct);
        if (parent == null || parent.DocumentType != InternalDocumentConstants.Sop || !parent.IsActive
            || parent.Status is not ("Draft" or "Published") || !await _access.CanViewAsync(id, user.FindFirstValue(ClaimTypes.NameIdentifier), ct))
            throw new SopSupportBatchException("Documents.SopSupport.InvalidParent");
        return parent;
    }

    private async Task<int> ValidateAsync(SopSupportBatchModel model, ClaimsPrincipal user, CancellationToken ct)
    {
        if (!MatchesParent(model, user)) throw new SopSupportBatchException("Documents.SopBatch.ParentLocked");
        await ValidateParentAsync(model.ParentId!.Value, user, ct);
        if (!model.ApplicableVersionId.HasValue || !await _db.InternalDocumentVersions.AsNoTracking().AnyAsync(x =>
            x.Id == model.ApplicableVersionId && x.DocumentId == model.ParentId && x.DeletedAt == null
            && (x.Status == "Draft" || x.Status == "Published"), ct))
            throw new SopSupportBatchException("Documents.SopSupport.InvalidApplicableVersion");
        if (!await _db.CommonCodes.AsNoTracking().AnyAsync(x => x.CodeType == InternalDocumentConstants.SopSupportType
            && x.Code == "GENERAL" && x.IsActive, ct)) throw new SopSupportBatchException("Documents.SopBatch.SeedRequired");
        var category = await _db.InternalDocumentCategories.AsNoTracking().SingleOrDefaultAsync(x =>
            x.CategoryCode == "SOP_SUPPORT_ROOT" && x.DocumentType == InternalDocumentConstants.SopSupport && x.IsActive && x.DeletedAt == null, ct);
        if (category == null || !InternalDocumentManagementScope.FromPrincipal(user).CanManage(category.DocumentType, category.CategoryCode))
            throw new UnauthorizedAccessException();
        if (model.Files.Count is < 1 or > 20) throw new SopSupportBatchException("Documents.SopBatch.FileCount");
        var invalid = model.Files.Where(x => string.IsNullOrWhiteSpace(x.FileName) || x.Length <= 0 || x.Length > MaxFileBytes
            || string.IsNullOrWhiteSpace(DisplayName(x)) || DisplayName(x).Length > 200).Select(x => x.FileName).ToArray();
        if (invalid.Length > 0) throw new SopSupportBatchException("Documents.SopBatch.InvalidFiles", string.Join(", ", invalid));
        // Single document upload has no extension allow-list. Do not invent one for batch.
        var names = model.Files.Select(DisplayName).ToArray();
        var duplicates = names.GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Where(x => x.Count() > 1).Select(x => x.Key).ToList();
        var existing = await _db.InternalDocumentMasters.AsNoTracking().Where(x => x.DocumentType == InternalDocumentConstants.SopSupport
            && x.ParentInternalDocumentId == model.ParentId && x.DeletedAt == null).Select(x => x.DocumentName).ToListAsync(ct);
        var existingNames = existing.Select(x => x.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        duplicates.AddRange(names.Where(existingNames.Contains));
        if (duplicates.Count > 0) throw new SopSupportBatchException("Documents.SopBatch.Duplicate", string.Join(", ", duplicates.Distinct(StringComparer.OrdinalIgnoreCase)));
        return category.Id;
    }

    public static string DisplayName(IFormFile file)
        => Path.GetFileNameWithoutExtension(Path.GetFileName(file.FileName.Replace('\\', '/').Trim())).Trim();

    public async Task<IReadOnlyList<int>> CreateAsync(SopSupportBatchModel model, ClaimsPrincipal user, CancellationToken ct)
    {
        var categoryId = await ValidateAsync(model, user, ct); // all names/files checked before storage or numbering
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var prepared = new List<FileUploadResultDto>();
        var commands = model.Files.Select(file => new InternalDocumentEditDto {
            DocumentType = InternalDocumentConstants.SopSupport, CategoryId = categoryId,
            DocumentName = DisplayName(file), ParentInternalDocumentId = model.ParentId,
            SupportTypeCode = "GENERAL", NewApplicableParentVersionId = model.ApplicableVersionId
        }).ToArray();
        try
        {
            for (var i = 0; i < model.Files.Count; i++)
                prepared.Add(await DocumentInitialUpload.PrepareAsync(_storage, commands[i], model.Files[i], userId, ct, true));
            var ids = new List<int>();
            await using (var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
            {
                // Same sequence row/key-range lock as single SOPS Create, taken before duplicate reads.
                const string sequenceKey = "IDOC_SOP_SUPPORT";
                await _db.NumberingSequences.FromSqlInterpolated(
                    $"SELECT * FROM [com].[NumberingSequence] WITH (UPDLOCK,HOLDLOCK) WHERE [DocType]={sequenceKey} AND [Year]=0")
                    .AsNoTracking().SingleOrDefaultAsync(ct);
                await ValidateAsync(model, user, ct); // repeat under lock, including duplicate race/parent/version
                for (var i = 0; i < model.Files.Count; i++)
                {
                    var id = await _documents.CreateAsync(commands[i], userId, ct);
                    await DocumentInitialUpload.CreateVersionAsync(_versions, id, commands[i], model.Files[i], userId, ct, prepared[i].FileMasterId);
                    await _audit.AddPendingAsync(new AuditLogCreateDto {
                        Action = "SOP_SUPPORT_CREATE", TargetType = "InternalDocumentMaster", TargetId = id.ToString(),
                        TargetCode = commands[i].DocumentCode, TargetName = commands[i].DocumentName,
                        ActorUserId = userId, Summary = "SOP support Batch Upload"
                    }, ct);
                    ids.Add(id);
                }
                await _db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            return ids;
        }
        catch (Exception ex)
        {
            // Transaction scope is disposed/rolled back before compensating prepared objects.
            _db.ChangeTracker.Clear();
            var error = ex as SopSupportBatchException ?? new SopSupportBatchException("Documents.SopBatch.Failed", inner: ex);
            error.CleanupIncomplete |= ex is FileStorageCompensationException;
            _logger.LogError(ex, "SOP support batch failed. ParentId: {ParentId}", model.ParentId);
            foreach (var file in prepared)
            {
                try { await _storage.DeleteAsync(file.ObjectName, userId, CancellationToken.None); }
                catch (Exception cleanup)
                {
                    _db.ChangeTracker.Clear();
                    error.CleanupIncomplete = true;
                    _logger.LogError(cleanup, "SOP support compensation failed. ObjectName: {ObjectName}", file.ObjectName);
                }
            }
            throw error;
        }
    }
}
