using GTec.Application.Documents;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Infrastructure.Services.Documents;

public class InternalDocumentAccessService(ApplicationDbContext db) : IInternalDocumentAccessService
{
    public Task<bool> CanViewAsync(int documentId, string? userId = null, CancellationToken cancellationToken = default)
        => CanAccessAsync(documentId, userId, download: false, cancellationToken);

    public Task<bool> CanDownloadAsync(int documentId, string? userId = null, CancellationToken cancellationToken = default)
        => CanAccessAsync(documentId, userId, download: true, cancellationToken);

    private async Task<bool> CanAccessAsync(int documentId, string? userId, bool download, CancellationToken ct)
    {
        var doc = await db.InternalDocumentMasters.AsNoTracking()
            .Where(d => d.Id == documentId && d.DeletedAt == null && d.IsActive)
            .Select(d => new { d.AccessScope, d.DocumentType, d.IsDownloadable })
            .SingleOrDefaultAsync(ct);
        if (doc == null || (download && !doc.IsDownloadable)) return false;
        if (doc.AccessScope is "INTERNAL" or "DEPARTMENT") return true;

        var grants = db.InternalDocumentPermissions.AsNoTracking()
            .Where(p => p.DocumentId == documentId && p.IsActive && p.DeletedAt == null
                && (download ? p.CanDownload : p.CanView));
        if (doc.DocumentType is not (InternalDocumentConstants.Sop or InternalDocumentConstants.SopSupport))
            return await grants.AnyAsync(ct);
        if (string.IsNullOrEmpty(userId)) return false;

        // A restricted SOP grant is scoped to its recorded subject.
        return await grants.AnyAsync(p =>
            (p.SubjectType == "User" && p.SubjectId == userId)
            || (p.SubjectType == "Role" && db.UserRoles.Any(r => r.UserId == userId && r.RoleId == p.SubjectId))
            || (p.SubjectType == "Department" && db.UserProfiles.Any(profile =>
                profile.UserId == userId && profile.IsActive && profile.Employee != null
                && profile.Employee.IsActive && profile.Employee.DepartmentId == p.SubjectId)), ct);
    }
}
