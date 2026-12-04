using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using WebPush;

namespace GTec.Procurix.Web.Services;

public sealed record PwaWebPushKeyMaterial(string Subject, string PublicKey, string PrivateKey);

public sealed class PwaWebPushKeyService
{
    private const int SingletonId = 1;
    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly IDataProtector _protector;

    public PwaWebPushKeyService(ApplicationDbContext db, IConfiguration configuration, IDataProtectionProvider dataProtectionProvider)
    {
        _db = db;
        _configuration = configuration;
        _protector = dataProtectionProvider.CreateProtector("GTec.Pwa.WebPush.VAPID.v1");
    }

    public async Task<PwaWebPushKeyMaterial> GetAsync(CancellationToken ct = default)
    {
        var configuredPublic = _configuration["WebPush:PublicKey"];
        var configuredPrivate = _configuration["WebPush:PrivateKey"];
        var configuredSubject = _configuration["WebPush:Subject"] ?? "mailto:it@gtecsi.com.tw";
        if (!string.IsNullOrWhiteSpace(configuredPublic) && !string.IsNullOrWhiteSpace(configuredPrivate))
            return new(configuredSubject, configuredPublic, configuredPrivate);

        var stored = await _db.PwaWebPushKeys.AsNoTracking().FirstOrDefaultAsync(x => x.Id == SingletonId, ct);
        if (stored != null)
            return new(stored.Subject, stored.PublicKey, _protector.Unprotect(stored.ProtectedPrivateKey));

        var generated = VapidHelper.GenerateVapidKeys();
        var entity = new PwaWebPushKey
        {
            Id = SingletonId,
            Subject = configuredSubject,
            PublicKey = generated.PublicKey,
            ProtectedPrivateKey = _protector.Protect(generated.PrivateKey),
            CreatedAt = DateTime.UtcNow
        };
        _db.PwaWebPushKeys.Add(entity);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            _db.Entry(entity).State = EntityState.Detached;
            stored = await _db.PwaWebPushKeys.AsNoTracking().FirstAsync(x => x.Id == SingletonId, ct);
            return new(stored.Subject, stored.PublicKey, _protector.Unprotect(stored.ProtectedPrivateKey));
        }
        return new(entity.Subject, entity.PublicKey, generated.PrivateKey);
    }
}
