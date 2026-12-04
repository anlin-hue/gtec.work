using GTec.Application.Iso;
using GTec.Application.Iso.Dtos;
using GTec.Application.Storage.Interfaces;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Iso
{
    public class IsoRecordDocumentDownloadService : IIsoRecordDocumentDownloadService
    {
        private readonly ApplicationDbContext _db;
        private readonly IFileStorageAppService _fileStorageAppService;
        private readonly IIsoRecordAccessService _accessService;
        private readonly IIsoDownloadFileNameService _downloadFileNameService;

        public IsoRecordDocumentDownloadService(
            ApplicationDbContext db,
            IFileStorageAppService fileStorageAppService,
            IIsoRecordAccessService accessService,
            IIsoDownloadFileNameService downloadFileNameService)
        {
            _db = db;
            _fileStorageAppService = fileStorageAppService;
            _accessService = accessService;
            _downloadFileNameService = downloadFileNameService;
        }

        public async Task<IsoRecordDownloadFileDto> DownloadAsync(
            int recordDocumentId,
            int? recordDocumentVersionId,
            string? currentUserId,
            string? ipAddress,
            string? userAgent,
            CancellationToken cancellationToken = default)
        {
            var access = await _accessService.GetRecordAccessAsync(recordDocumentId, currentUserId, cancellationToken);
            if (!access.CanDownload)
            {
                throw new UnauthorizedAccessException("你沒有下載此 ISO 記錄文件的權限。");
            }

            var versionQuery = _db.IsoRecordDocumentVersions
                .Include(x => x.RecordDocument)
                    .ThenInclude(x => x.Project)
                .Include(x => x.RecordDocument)
                    .ThenInclude(x => x.OwnerDepartment)
                .Include(x => x.RecordDocument)
                    .ThenInclude(x => x.Employee)
                .Include(x => x.FileMaster)
                .Where(x => x.RecordDocumentId == recordDocumentId && x.DeletedAt == null);

            versionQuery = recordDocumentVersionId.HasValue
                ? versionQuery.Where(x => x.Id == recordDocumentVersionId.Value)
                : versionQuery.Where(x => x.IsCurrent);

            var version = await versionQuery
                .OrderByDescending(x => x.IsCurrent)
                .ThenByDescending(x => x.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (version == null)
            {
                throw new InvalidOperationException("找不到可下載的 ISO 記錄文件版本。 ");
            }

            if (version.FileMasterId == null || version.FileMaster == null)
            {
                throw new InvalidOperationException("此版本尚未關聯實體檔案，無法下載。 ");
            }

            if (!version.FileMaster.IsActive || !version.FileMaster.IsDownloadable)
            {
                throw new InvalidOperationException("此檔案目前已停用或不允許下載。 ");
            }

            var downloadResult = await _fileStorageAppService.DownloadAsync(
                version.FileMaster.ObjectName,
                currentUserId,
                ipAddress,
                userAgent,
                cancellationToken);

            var downloadFileName = _downloadFileNameService.BuildRecordDocumentFileName(
                version.RecordDocument.FormCode,
                version.RecordDocument.FormName,
                version.RecordDocument.ReferenceType,
                version.RecordDocument.ReferenceNo,
                version.RecordDocument.Project?.ProjectNo,
                version.RecordDocument.OwnerDepartment.DepartmentCode,
                version.RecordDocument.Employee?.EmployeeNo,
                version.RecordDocument.RecordDate,
                version.RecordDocument.SequenceNo,
                version.FileMaster.OriginalFileName);

            downloadResult.FileName = downloadFileName;

            _db.IsoRecordDocumentDownloadLogs.Add(new IsoRecordDocumentDownloadLog
            {
                RecordDocumentId = recordDocumentId,
                RecordDocumentVersionId = version.Id,
                FileMasterId = version.FileMasterId,
                DownloadedById = Truncate(currentUserId, 450),
                DownloadedAt = DateTime.UtcNow,
                DownloadFileName = Truncate(downloadFileName, 255),
                IpAddress = Truncate(ipAddress, 64),
                UserAgent = Truncate(userAgent, 512),
                Remark = "ISO 記錄文件下載"
            });

            await _db.SaveChangesAsync(cancellationToken);

            return new IsoRecordDownloadFileDto
            {
                File = downloadResult,
                RecordDocumentId = recordDocumentId,
                RecordDocumentVersionId = version.Id,
                FileMasterId = version.FileMasterId.Value,
                DownloadFileName = downloadFileName
            };
        }

        private static string? Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            return value.Length <= maxLength ? value : value[..maxLength];
        }
    }
}
