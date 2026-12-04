using System.Globalization;
using GTec.Application.Localization;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Infrastructure.Services.Localization;

public sealed class CurrentCulture : ICurrentCulture
{
    public string Name => SupportedLanguages.Normalize(CultureInfo.CurrentUICulture.Name) ?? SupportedLanguages.Default;
}
// Fresh batched reads per request. No process-wide cache or cross-instance invalidation dependency.
public sealed class LocalizationLookupService(ApplicationDbContext db, ICurrentCulture culture) : ILocalizationLookupService
{
    public async Task<IReadOnlyList<LocalizedCodeList>> CodeListsAsync(IEnumerable<string> codeTypes, CancellationToken ct = default)
    {
        var types = codeTypes.Distinct(StringComparer.Ordinal).ToArray();
        var codes = await db.CommonCodes.AsNoTracking().Where(x => types.Contains(x.CodeType))
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToListAsync(ct);
        var ids = codes.Select(x => x.Id).ToArray();
        var name = culture.Name;
        var rows = await db.CodeListTranslations.AsNoTracking().Where(x => ids.Contains(x.CodeListId)
            && (x.Culture == name || x.Culture == SupportedLanguages.Default)).ToListAsync(ct);
        var translations = rows.ToLookup(x => x.CodeListId);
        return codes.Select(x => new LocalizedCodeList(x.Id, x.CodeType, x.Code,
            TranslationFallback.Text(translations[x.Id],name,t=>t.Culture,t=>t.Name,x.Name)!,
            TranslationFallback.Text(translations[x.Id],name,t=>t.Culture,t=>t.Description,x.Description),x.SortOrder,x.IsActive)).ToArray();
    }
    public async Task<IReadOnlyDictionary<string,string>> UnitDisplayMapAsync(IReadOnlyDictionary<string,string> original,CancellationToken ct = default)
    {
        var codes=original.Keys.ToArray();
        var units=await db.Units.AsNoTracking().Where(x=>x.IsActive && codes.Contains(x.UnitCode))
            .Select(x=>new { x.Id,x.UnitCode,x.UnitName,x.DisplaySymbol }).ToListAsync(ct);
        var translated=await UnitsAsync(units.Select(x=>x.Id),ct);
        var result=new Dictionary<string,string>(original,StringComparer.OrdinalIgnoreCase);
        // Preserve every original alias key and ambiguous symbol. This is display only, not matching.
        var unambiguous=units.GroupBy(x=>string.IsNullOrWhiteSpace(x.DisplaySymbol)?x.UnitName:x.DisplaySymbol!,StringComparer.OrdinalIgnoreCase)
            .Where(x=>x.Count()==1).ToDictionary(x=>x.Key,x=>translated[x.Single().Id].DisplaySymbol,StringComparer.OrdinalIgnoreCase);
        foreach(var pair in original)
            if(unambiguous.TryGetValue(pair.Value,out var display))result[pair.Key]=display;
        foreach(var unit in units)result[unit.UnitCode]=translated[unit.Id].DisplaySymbol;
        return result;
    }
    public async Task<IReadOnlyDictionary<int,LocalizedUnit>> UnitsAsync(IEnumerable<int> ids, CancellationToken ct = default)
    {
        var keys = ids.Distinct().ToArray();
        var units = await db.Units.AsNoTracking().Where(x => keys.Contains(x.Id)).ToListAsync(ct);
        var name = culture.Name;
        var rows = await db.UnitTranslations.AsNoTracking().Where(x => keys.Contains(x.UnitId)
            && (x.Culture == name || x.Culture == SupportedLanguages.Default)).ToListAsync(ct);
        var translations = rows.ToLookup(x => x.UnitId);
        return units.ToDictionary(x => x.Id, x => new LocalizedUnit(x.Id,x.UnitCode,
            TranslationFallback.Text(translations[x.Id],name,t=>t.Culture,t=>t.UnitName,x.UnitName)!,
            TranslationFallback.Text(translations[x.Id],name,t=>t.Culture,t=>t.DisplaySymbol,string.IsNullOrWhiteSpace(x.DisplaySymbol)?x.UnitName:x.DisplaySymbol)!,
            TranslationFallback.Text(translations[x.Id],name,t=>t.Culture,t=>t.Description,null)));
    }
}
