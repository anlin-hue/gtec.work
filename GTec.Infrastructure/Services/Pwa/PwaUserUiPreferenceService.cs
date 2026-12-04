using GTec.Application.Pwa;
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace GTec.Infrastructure.Services.Pwa;

public sealed class PwaUserUiPreferenceService : IPwaUserUiPreferenceService
{
    private readonly ApplicationDbContext _db;

    public PwaUserUiPreferenceService(ApplicationDbContext db) => _db = db;

    public async Task<string?> GetValueAsync(string userId, string scope, string preferenceKey, CancellationToken cancellationToken = default)
    {
        try
        {
            return await _db.UserUiPreferences.AsNoTracking()
                .Where(x => x.UserId == userId && x.Scope == scope && x.PreferenceKey == preferenceKey)
                .Select(x => x.PreferenceValue)
                .FirstOrDefaultAsync(cancellationToken);
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            // 佈署期間資料表尚未套用時，PWA 先退回系統預設，不讓共用 Bottom Navigation 整站失效。
            return null;
        }
    }

    public async Task SetValueAsync(string userId, string scope, string preferenceKey, string valueType, string? preferenceValue, int schemaVersion = 1, CancellationToken cancellationToken = default)
    {
        var entity = await _db.UserUiPreferences
            .FirstOrDefaultAsync(x => x.UserId == userId && x.Scope == scope && x.PreferenceKey == preferenceKey, cancellationToken);
        var now = DateTime.UtcNow;
        if (entity is null)
        {
            entity = new UserUiPreference
            {
                UserId = userId,
                Scope = scope,
                PreferenceKey = preferenceKey,
                ValueType = valueType,
                PreferenceValue = preferenceValue,
                SchemaVersion = Math.Max(1, schemaVersion),
                CreatedAt = now
            };
            _db.UserUiPreferences.Add(entity);
        }
        else
        {
            entity.ValueType = valueType;
            entity.PreferenceValue = preferenceValue;
            entity.SchemaVersion = Math.Max(1, schemaVersion);
            entity.UpdatedAt = now;
        }
        await _db.SaveChangesAsync(cancellationToken);
    }
}
