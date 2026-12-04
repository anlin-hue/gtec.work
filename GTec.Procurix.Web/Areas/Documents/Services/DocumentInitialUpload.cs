using GTec.Application.Documents;
using GTec.Application.Documents.Dtos;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;

namespace GTec.Procurix.Web.Areas.Documents.Services;

// Single Create and SOP batch use the same preparation, default version and attachment flow.
public static class DocumentInitialUpload
{
    public static async Task<FileUploadResultDto> PrepareAsync(IFileStorageAppService storage,
        InternalDocumentEditDto model, IFormFile file, string? userId, CancellationToken ct,
        bool reportCompensationFailure = false)
    {
        await using var stream = file.OpenReadStream();
        return await storage.UploadAsync(new FileUploadRequestDto {
            Content = stream, OriginalFileName = file.FileName, DisplayName = file.FileName,
            ContentType = file.ContentType, FileSizeBytes = file.Length,
            Prefix = "documents/internal/" + model.DocumentType.ToLowerInvariant(), ModuleCode = "INTERNAL_DOCUMENT",
            ReferenceType = "INTERNAL_DOCUMENT_PREPARE", ReferenceId = "", FileCategory = model.DocumentType,
            VersionNo = model.NewVersionNo, Description = model.NewVersionChangeSummary,
            AccessScope = "PRIVATE", IsPublic = false, IsDownloadable = model.IsDownloadable, UserId = userId,
            ReportCompensationFailure = reportCompensationFailure
        }, ct);
    }

    public static async Task<int> CreateVersionAsync(IInternalDocumentVersionService versions, int documentId,
        InternalDocumentEditDto model, IFormFile file, string? userId, CancellationToken ct, int? preparedId = null)
    {
        await using var stream = file.OpenReadStream();
        var versionId = await versions.CreateAsync(new InternalDocumentVersionUploadDto {
            ApplicableParentVersionId = model.NewApplicableParentVersionId, DocumentId = documentId,
            VersionNo = model.NewVersionNo?.Trim() ?? "1.0", PublishDate = model.NewVersionPublishDate ?? DateTime.Today,
            EffectiveDate = model.NewVersionPublishDate ?? DateTime.Today, RevisionDate = model.NewVersionPublishDate ?? DateTime.Today,
            ChangeSummary = string.IsNullOrWhiteSpace(model.NewVersionChangeSummary)
                ? (model.Id.HasValue ? "新增版本" : "建立初版") : model.NewVersionChangeSummary.Trim(),
            DisplayFileName = file.FileName, Status = "Published", IsCurrent = true,
            FileContent = preparedId.HasValue ? Stream.Null : stream, OriginalFileName = file.FileName,
            ContentType = file.ContentType, FileSizeBytes = file.Length
        }, userId, ct);
        if (preparedId.HasValue)
            await versions.AttachFileAsync(versionId, preparedId.Value, file.FileName, file.FileName, userId, ct);
        return versionId;
    }
}
