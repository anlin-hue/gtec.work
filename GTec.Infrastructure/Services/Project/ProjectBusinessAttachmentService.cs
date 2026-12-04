using GTec.Application.Common.Validation;
using GTec.Application.Project;
using GTec.Application.Project.Dtos;
using GTec.Application.Storage.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Project
{
    public class ProjectBusinessAttachmentService : IProjectBusinessAttachmentService
    {
        public const string Contract = "PROJECT_CONTRACT";
        public const string Billing = "PROJECT_CONTRACT_BILLING";
        public const string Valuation = "PROJECT_CONTRACT_VALUATION";
        public const string WorkflowForm = "PROJECT_WORKFLOW_FORM";

        private readonly ApplicationDbContext _db;
        private readonly IFileStorageAppService _storage;

        public ProjectBusinessAttachmentService(ApplicationDbContext db, IFileStorageAppService storage)
        {
            _db = db;
            _storage = storage;
        }

        public async Task<IReadOnlyList<ProjectBusinessAttachmentDto>> GetListAsync(string referenceType, int referenceId, CancellationToken cancellationToken = default)
        {
            referenceType = NormalizeReferenceType(referenceType);
            await EnsureReferenceExistsAsync(referenceType, referenceId, cancellationToken);

            if (referenceType == WorkflowForm)
            {
                var rows = await (from a in _db.ProjectWorkflowFormAttachments.AsNoTracking()
                                  join f in _db.FileMasters.AsNoTracking() on a.FileMasterId equals f.Id
                                  where a.ProjectWorkflowFormId == referenceId && a.IsActive && a.DeletedAt == null && f.IsActive && f.DeletedAt == null
                                  orderby a.SortOrder, a.CreatedAt descending
                                  select new { Attachment = a, File = f }).ToListAsync(cancellationToken);
                return rows.Select(x => Map(x.Attachment.Id, referenceId, referenceType, x.Attachment.AttachmentTypeCode, x.Attachment.Title, x.Attachment.Description, x.Attachment.SortOrder, x.Attachment.CreatedById, x.Attachment.CreatedAt, x.File)).ToList();
            }
            if (referenceType == Contract)
            {
                var rows = await (from a in _db.ProjectContractAttachments.AsNoTracking()
                                  join f in _db.FileMasters.AsNoTracking() on a.FileMasterId equals f.Id
                                  where a.ProjectContractId == referenceId && a.IsActive && a.DeletedAt == null && f.IsActive && f.DeletedAt == null
                                  orderby a.SortOrder, a.CreatedAt descending
                                  select new { Attachment = a, File = f }).ToListAsync(cancellationToken);
                return rows.Select(x => Map(x.Attachment.Id, referenceId, referenceType, x.Attachment.AttachmentTypeCode, x.Attachment.Title, x.Attachment.Description, x.Attachment.SortOrder, x.Attachment.CreatedById, x.Attachment.CreatedAt, x.File)).ToList();
            }
            if (referenceType == Billing)
            {
                var rows = await (from a in _db.ProjectContractBillingAttachments.AsNoTracking()
                                  join f in _db.FileMasters.AsNoTracking() on a.FileMasterId equals f.Id
                                  where a.ProjectContractBillingId == referenceId && a.IsActive && a.DeletedAt == null && f.IsActive && f.DeletedAt == null
                                  orderby a.SortOrder, a.CreatedAt descending
                                  select new { Attachment = a, File = f }).ToListAsync(cancellationToken);
                return rows.Select(x => Map(x.Attachment.Id, referenceId, referenceType, x.Attachment.AttachmentTypeCode, x.Attachment.Title, x.Attachment.Description, x.Attachment.SortOrder, x.Attachment.CreatedById, x.Attachment.CreatedAt, x.File)).ToList();
            }
            else
            {
                var rows = await (from a in _db.ProjectContractValuationAttachments.AsNoTracking()
                                  join f in _db.FileMasters.AsNoTracking() on a.FileMasterId equals f.Id
                                  where a.ProjectContractValuationId == referenceId && a.IsActive && a.DeletedAt == null && f.IsActive && f.DeletedAt == null
                                  orderby a.SortOrder, a.CreatedAt descending
                                  select new { Attachment = a, File = f }).ToListAsync(cancellationToken);
                return rows.Select(x => Map(x.Attachment.Id, referenceId, referenceType, x.Attachment.AttachmentTypeCode, x.Attachment.Title, x.Attachment.Description, x.Attachment.SortOrder, x.Attachment.CreatedById, x.Attachment.CreatedAt, x.File)).ToList();
            }
        }

        public async Task UploadManyAsync(string referenceType, int referenceId, string fileCategory, string? description,
            IReadOnlyList<(Stream Content, string FileName, string? ContentType, long Length)> files,
            string? userId, CancellationToken cancellationToken = default)
        {
            referenceType = NormalizeReferenceType(referenceType);
            if (files == null || files.Count == 0) throw new InvalidOperationException("請選擇至少一個附件。");
            var prefix = await BuildPrefixAsync(referenceType, referenceId, cancellationToken);
            var category = NormalizeCategory(fileCategory);
            var nextSort = await GetNextSortOrderAsync(referenceType, referenceId, cancellationToken);

            foreach (var file in files)
            {
                FileUploadValidator.ThrowIfInvalid(file.FileName, file.ContentType, file.Length, FileUploadValidationPolicy.ProjectDocument, "附件");
                FileUploadResultDto? uploaded = null;
                try
                {
                    uploaded = await _storage.UploadAsync(new FileUploadRequestDto
                    {
                        Content = file.Content,
                        OriginalFileName = file.FileName,
                        DisplayName = file.FileName,
                        ContentType = file.ContentType,
                        FileSizeBytes = file.Length,
                        Prefix = prefix,
                        ModuleCode = referenceType,
                        ReferenceType = referenceType,
                        ReferenceId = referenceId.ToString(),
                        FileCategory = category,
                        Description = description,
                        SourceType = "UPLOAD",
                        AccessScope = "INTERNAL",
                        IsPublic = false,
                        IsDownloadable = true,
                        SortOrder = nextSort,
                        UserId = userId
                    }, cancellationToken);

                    AddRelation(referenceType, referenceId, uploaded.FileMasterId, category, file.FileName, description, nextSort, userId);
                    await _db.SaveChangesAsync(cancellationToken);
                    nextSort += 10;
                }
                catch
                {
                    if (uploaded != null)
                    {
                        var orphan = await _db.FileMasters.AsNoTracking().FirstOrDefaultAsync(x => x.Id == uploaded.FileMasterId, CancellationToken.None);
                        if (orphan != null)
                        {
                            try { await _storage.DeleteAsync(orphan.ObjectName, userId, CancellationToken.None); } catch { }
                        }
                    }
                    throw;
                }
            }
        }

        public async Task<CloudStorageDownloadResult> DownloadAsync(string referenceType, int referenceId, int fileMasterId,
            string? userId, string? ipAddress, string? userAgent, CancellationToken cancellationToken = default)
        {
            referenceType = NormalizeReferenceType(referenceType);
            var file = await FindLinkedFileAsync(referenceType, referenceId, fileMasterId, cancellationToken);
            return await _storage.DownloadAsync(file.ObjectName, userId, ipAddress, userAgent, cancellationToken);
        }

        public async Task DeleteAsync(string referenceType, int referenceId, int fileMasterId, string? userId, CancellationToken cancellationToken = default)
        {
            referenceType = NormalizeReferenceType(referenceType);
            var file = await FindLinkedFileAsync(referenceType, referenceId, fileMasterId, cancellationToken);
            var now = DateTime.UtcNow;
            if (referenceType == WorkflowForm)
            {
                var row = await _db.ProjectWorkflowFormAttachments.FirstAsync(x => x.ProjectWorkflowFormId == referenceId && x.FileMasterId == fileMasterId && x.IsActive && x.DeletedAt == null, cancellationToken);
                row.IsActive = false; row.DeletedAt = now; row.DeletedById = userId;
            }
            else if (referenceType == Contract)
            {
                var row = await _db.ProjectContractAttachments.FirstAsync(x => x.ProjectContractId == referenceId && x.FileMasterId == fileMasterId && x.IsActive && x.DeletedAt == null, cancellationToken);
                row.IsActive = false; row.DeletedAt = now; row.DeletedById = userId;
            }
            else if (referenceType == Billing)
            {
                var row = await _db.ProjectContractBillingAttachments.FirstAsync(x => x.ProjectContractBillingId == referenceId && x.FileMasterId == fileMasterId && x.IsActive && x.DeletedAt == null, cancellationToken);
                row.IsActive = false; row.DeletedAt = now; row.DeletedById = userId;
            }
            else
            {
                var row = await _db.ProjectContractValuationAttachments.FirstAsync(x => x.ProjectContractValuationId == referenceId && x.FileMasterId == fileMasterId && x.IsActive && x.DeletedAt == null, cancellationToken);
                row.IsActive = false; row.DeletedAt = now; row.DeletedById = userId;
            }
            await _db.SaveChangesAsync(cancellationToken);
            await _storage.DeleteAsync(file.ObjectName, userId, cancellationToken);
        }

        private void AddRelation(string type, int referenceId, int fileMasterId, string category, string title, string? description, int sortOrder, string? userId)
        {
            var now = DateTime.UtcNow;
            if (type == WorkflowForm) _db.ProjectWorkflowFormAttachments.Add(new ProjectWorkflowFormAttachment { ProjectWorkflowFormId = referenceId, FileMasterId = fileMasterId, AttachmentTypeCode = category, Title = title, Description = description, SortOrder = sortOrder, IsActive = true, CreatedById = userId, CreatedAt = now });
            else if (type == Contract) _db.ProjectContractAttachments.Add(new ProjectContractAttachment { ProjectContractId = referenceId, FileMasterId = fileMasterId, AttachmentTypeCode = category, Title = title, Description = description, SortOrder = sortOrder, IsActive = true, CreatedById = userId, CreatedAt = now });
            else if (type == Billing) _db.ProjectContractBillingAttachments.Add(new ProjectContractBillingAttachment { ProjectContractBillingId = referenceId, FileMasterId = fileMasterId, AttachmentTypeCode = category, Title = title, Description = description, SortOrder = sortOrder, IsActive = true, CreatedById = userId, CreatedAt = now });
            else _db.ProjectContractValuationAttachments.Add(new ProjectContractValuationAttachment { ProjectContractValuationId = referenceId, FileMasterId = fileMasterId, AttachmentTypeCode = category, Title = title, Description = description, SortOrder = sortOrder, IsActive = true, CreatedById = userId, CreatedAt = now });
        }

        private async Task<int> GetNextSortOrderAsync(string type, int id, CancellationToken ct)
        {
            if (type == WorkflowForm) return (await _db.ProjectWorkflowFormAttachments.Where(x => x.ProjectWorkflowFormId == id).MaxAsync(x => (int?)x.SortOrder, ct) ?? 0) + 10;
            if (type == Contract) return (await _db.ProjectContractAttachments.Where(x => x.ProjectContractId == id).MaxAsync(x => (int?)x.SortOrder, ct) ?? 0) + 10;
            if (type == Billing) return (await _db.ProjectContractBillingAttachments.Where(x => x.ProjectContractBillingId == id).MaxAsync(x => (int?)x.SortOrder, ct) ?? 0) + 10;
            return (await _db.ProjectContractValuationAttachments.Where(x => x.ProjectContractValuationId == id).MaxAsync(x => (int?)x.SortOrder, ct) ?? 0) + 10;
        }

        private async Task<FileMaster> FindLinkedFileAsync(string type, int id, int fileMasterId, CancellationToken ct)
        {
            bool linked = type == WorkflowForm
                ? await _db.ProjectWorkflowFormAttachments.AnyAsync(x => x.ProjectWorkflowFormId == id && x.FileMasterId == fileMasterId && x.IsActive && x.DeletedAt == null, ct)
                : type == Contract
                ? await _db.ProjectContractAttachments.AnyAsync(x => x.ProjectContractId == id && x.FileMasterId == fileMasterId && x.IsActive && x.DeletedAt == null, ct)
                : type == Billing
                    ? await _db.ProjectContractBillingAttachments.AnyAsync(x => x.ProjectContractBillingId == id && x.FileMasterId == fileMasterId && x.IsActive && x.DeletedAt == null, ct)
                    : await _db.ProjectContractValuationAttachments.AnyAsync(x => x.ProjectContractValuationId == id && x.FileMasterId == fileMasterId && x.IsActive && x.DeletedAt == null, ct);
            if (!linked) throw new KeyNotFoundException("找不到指定附件關聯。");
            return await _db.FileMasters.AsNoTracking().FirstOrDefaultAsync(x => x.Id == fileMasterId && x.IsActive && x.DeletedAt == null, ct) ?? throw new KeyNotFoundException("找不到指定附件。");
        }

        private async Task<string> BuildPrefixAsync(string referenceType, int referenceId, CancellationToken cancellationToken)
        {
            if (referenceType == WorkflowForm)
            {
                var row = await _db.ProjectWorkflowForms.AsNoTracking().FirstOrDefaultAsync(x => x.Id == referenceId && x.IsActive, cancellationToken) ?? throw new KeyNotFoundException("找不到指定專案流程表單。");
                return $"project/workflow-forms/{Safe(row.FormNo)}/attachments";
            }
            if (referenceType == Contract)
            {
                var row = await _db.ProjectContracts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == referenceId && x.DeletedAt == null, cancellationToken) ?? throw new KeyNotFoundException("找不到指定合約。");
                return $"project/contracts/{Safe(row.ContractNo)}/attachments";
            }
            if (referenceType == Billing)
            {
                var row = await _db.ProjectContractBillings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == referenceId && x.DeletedAt == null, cancellationToken) ?? throw new KeyNotFoundException("找不到指定上包請款。");
                return $"project/contracts/billings/{Safe(row.BillingNo)}/attachments";
            }
            var valuation = await _db.ProjectContractValuations.AsNoTracking().FirstOrDefaultAsync(x => x.Id == referenceId && x.DeletedAt == null, cancellationToken) ?? throw new KeyNotFoundException("找不到指定下包估驗。");
            return $"project/contracts/valuations/{Safe(valuation.ValuationNo)}/attachments";
        }

        private async Task EnsureReferenceExistsAsync(string referenceType, int referenceId, CancellationToken cancellationToken) => _ = await BuildPrefixAsync(referenceType, referenceId, cancellationToken);

        private static ProjectBusinessAttachmentDto Map(long attachmentId, int referenceId, string referenceType, string category, string? title, string? description, int sortOrder, string? createdById, DateTime createdAt, FileMaster f) => new()
        {
            AttachmentId = attachmentId, FileMasterId = f.Id, ReferenceId = referenceId, ReferenceType = referenceType,
            FileCategory = category, FileCategoryName = CategoryName(category), DisplayName = string.IsNullOrWhiteSpace(title) ? (string.IsNullOrWhiteSpace(f.DisplayName) ? f.OriginalFileName : f.DisplayName!) : title!,
            OriginalFileName = f.OriginalFileName, ContentType = f.ContentType, FileSizeBytes = f.FileSizeBytes, SizeText = FormatSize(f.FileSizeBytes),
            Description = description, CreatedById = createdById, SortOrder = sortOrder, CreatedAt = createdAt
        };

        private static string NormalizeReferenceType(string value) => value?.Trim().ToUpperInvariant() switch { Contract => Contract, Billing => Billing, Valuation => Valuation, WorkflowForm => WorkflowForm, _ => throw new InvalidOperationException("不支援的附件關聯類型。") };
        private static string NormalizeCategory(string? value) => string.IsNullOrWhiteSpace(value) ? "OTHER" : value.Trim().ToUpperInvariant()[..Math.Min(value.Trim().Length, 50)];
        private static string Safe(string value) => string.Concat((value ?? "item").Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
        private static string CategoryName(string code) => code switch
        {
            "CONTRACT_DOCUMENT" => "合約文件", "QUOTATION" => "報價／議價文件", "CHANGE_DOCUMENT" => "合約變更文件", "WARRANTY_DOCUMENT" => "保固文件",
            "BILLING_STATEMENT" => "請款單", "INVOICE_REQUEST" => "發票申請單", "INVOICE" => "發票", "RECEIPT_PROOF" => "收款證明",
            "VALUATION_STATEMENT" => "估驗單", "VENDOR_BILLING" => "廠商請款單", "DEDUCTION_DETAIL" => "扣款明細", "PAYMENT_PROOF" => "付款證明", "APPROVAL_DOCUMENT" => "已簽核文件", _ => "其他附件"
        };
        private static string FormatSize(long bytes) => bytes >= 1048576 ? $"{bytes / 1048576d:N1} MB" : $"{Math.Max(1, bytes / 1024d):N1} KB";
    }
}
