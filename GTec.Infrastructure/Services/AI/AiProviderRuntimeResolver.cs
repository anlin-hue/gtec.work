using System.Text.Json;
using System.Text.RegularExpressions;
using GTec.Application.AI;
using GTec.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
namespace GTec.Infrastructure.Services.AI;
public sealed class AiProviderRuntimeResolver(ApplicationDbContext db,IConfiguration configuration,ILogger<AiProviderRuntimeResolver> logger) : IAiProviderRuntimeResolver
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive=true };
    private bool ensured;
    public async Task EnsureDefaultsAsync(CancellationToken ct=default)
    {
        if(ensured)return;
        var existing=await db.SystemSettings.AsNoTracking().Where(x=>x.SettingKey=="AIProvider.OPENAI"||x.SettingKey=="AIProvider.DEEPSEEK"||x.SettingKey=="AIProvider.GEMINI").Select(x=>x.SettingKey).ToListAsync(ct);
        foreach(var code in new[]{"DEEPSEEK","OPENAI","GEMINI"})
        {
            var p=AiProviderDefaults.Create(code,configuration);var key="AIProvider."+code;
            if(existing.Contains(key,StringComparer.OrdinalIgnoreCase))continue;
            logger.LogInformation("AI provider row missing: {Provider}; ensuring defaults",code);
            const string sql = """
SET XACT_ABORT ON;
BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lockResult int;
 EXEC @lockResult=sys.sp_getapplock @Resource=N'GTec.AIProvider.DefaultSeed',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=15000;
 IF @lockResult<0 THROW 51657,'AI provider seed lock unavailable.',1;
 IF NOT EXISTS(SELECT 1 FROM cfg.SystemSetting WITH(UPDLOCK,HOLDLOCK) WHERE SettingKey=@key)
  INSERT cfg.SystemSetting(SettingGroup,SettingKey,SettingName,SettingValue,ValueType,Description,IsEncrypted,IsSystem,IsEditable,SortOrder,CreatedAt)
  VALUES(N'AIProvider',@key,@name,@json,N'Json',N'657 Fix01; no API key stored.',0,1,1,@priority,SYSUTCDATETIME());
 COMMIT TRANSACTION;
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
""";
            await db.Database.ExecuteSqlRawAsync(sql,new object[]{new SqlParameter("@key",key),new SqlParameter("@name","AI Provider - "+p.Name),new SqlParameter("@json",JsonSerializer.Serialize(p,Json)),new SqlParameter("@priority",p.Priority)},ct);
            logger.LogInformation("AI provider default ensured: {Provider}; existing values preserved",code);
        }
        ensured=true;
    }
    public async Task<IReadOnlyList<AiProviderConfig>> GetAllAsync(CancellationToken ct=default)
    {
        await EnsureDefaultsAsync(ct);
        var rows=await db.SystemSettings.AsNoTracking().Where(x=>x.SettingGroup=="AIProvider"||x.SettingKey.StartsWith("AIProvider.")).Select(x=>new{x.SettingKey,x.SettingGroup,x.SettingValue}).ToListAsync(ct);
        var result=new List<AiProviderConfig>();
        foreach(var row in rows)
        {
            AiProviderConfig? p=null;
            try { p=JsonSerializer.Deserialize<AiProviderConfig>(row.SettingValue??"",Json); }
            catch(JsonException) { logger.LogWarning("Invalid AI provider JSON for {SettingKey}",row.SettingKey); }
            var code=AiProviderDefaults.Normalize(row.SettingKey.Replace("AIProvider.",""));
            if(p==null||row.SettingGroup!="AIProvider"||AiProviderDefaults.Normalize(p.Code)!=code)
            { p=new AiProviderConfig{Code=code,Name=code,Remark="Ai.Runtime.InvalidConfig"}; }
            p.Code=code;result.Add(p);
        }
        return result.OrderByDescending(x=>x.IsDefault).ThenBy(x=>x.Priority).ThenBy(x=>x.Code).ToArray();
    }
    public async Task<IReadOnlyList<AiProviderConfig>> GetEnabledAsync(CancellationToken ct=default) => (await GetAllAsync(ct)).Where(x=>GetAvailabilityStatus(x).Available).ToArray();
    public async Task<AiProviderConfig?> GetDefaultAsync(CancellationToken ct=default) => (await GetEnabledAsync(ct)).FirstOrDefault();
    public async Task<AiProviderConfig?> GetByCodeAsync(string code,CancellationToken ct=default) => (await GetAllAsync(ct)).FirstOrDefault(x=>x.Code==AiProviderDefaults.Normalize(code));
    private async Task<IReadOnlyList<AiProviderConfig>> Capabilities(AiCapability required,CancellationToken ct) => (await GetAllAsync(ct)).Where(x=>GetAvailabilityStatus(x,required).Available).ToArray();
    public Task<IReadOnlyList<AiProviderConfig>> GetVisionProvidersAsync(CancellationToken ct=default)=>Capabilities(AiCapability.Vision,ct);
    public Task<IReadOnlyList<AiProviderConfig>> GetStructuredProvidersAsync(CancellationToken ct=default)=>Capabilities(AiCapability.Structured,ct);
    public Task<IReadOnlyList<AiProviderConfig>> GetWebSearchProvidersAsync(CancellationToken ct=default)=>Capabilities(AiCapability.WebSearch,ct);
    public string? ResolveApiKey(AiProviderConfig p)=>AiApiKeyResolution.Resolve(configuration,p).Value;
    public bool IsApiKeyConfigured(AiProviderConfig p)=>!string.IsNullOrWhiteSpace(ResolveApiKey(p));
    public AiProviderAvailability GetAvailabilityStatus(AiProviderConfig? p,AiCapability required=AiCapability.Chat)
    {
        var key=p==null?new AiResolvedKey(null,"Missing"):AiApiKeyResolution.Resolve(configuration,p);
        var reason=p==null?"MissingConfig":p.Remark=="Ai.Runtime.InvalidConfig"?"InvalidConfig":
            p.Code is not ("OPENAI" or "DEEPSEEK" or "GEMINI")?"UnknownProvider":!p.Enabled?"Disabled":
            string.IsNullOrWhiteSpace(p.Model)?"ModelMissing":
            !Uri.TryCreate(p.BaseUrl,UriKind.Absolute,out var uri)||uri.Scheme!=Uri.UriSchemeHttps||!string.IsNullOrEmpty(uri.UserInfo)?"InvalidBaseUrl":
            string.IsNullOrWhiteSpace(key.Value)?"ApiKeyMissing":
            required.HasFlag(AiCapability.Vision)&&(!p.SupportsVision||!SupportsImageModel(p))?"VisionUnsupported":
            required.HasFlag(AiCapability.Structured)&&!p.SupportsStructuredOutput?"StructuredUnsupported":
            required.HasFlag(AiCapability.WebSearch)&&!p.SupportsWebSearch?"WebSearchUnsupported":"Available";
        logger.LogDebug("AI provider {Provider} unavailable: {Reason}; key source {Source}",p?.Code,reason,key.Source);
        return new(reason=="Available","Ai.Runtime."+reason,key.Source);
    }
    private static bool SupportsImageModel(AiProviderConfig p)
    {
        var model=p.Model.Trim().Replace("models/","");
        string[] openAi=["gpt-6-astra","gpt-5.6-sol","gpt-5.6-terra","gpt-5.6-luna","gpt-5.5","gpt-5.4","gpt-5.4-mini","gpt-5.4-nano","gpt-5.2","gpt-5.1","gpt-5","gpt-5-mini","gpt-5-nano","gpt-4.1","gpt-4.1-mini","gpt-4.1-nano","gpt-4o","gpt-4o-mini"];
        return p.Code switch { "OPENAI"=>openAi.Any(x=>model==x||Regex.IsMatch(model,"^"+Regex.Escape(x)+@"-\d{4}-\d{2}-\d{2}$")),"DEEPSEEK"=>Regex.IsMatch(model,@"^deepseek-.*vision",RegexOptions.IgnoreCase),"GEMINI"=>Regex.IsMatch(model,@"^gemini-(2\.5|3(\.[0-9]+)?)-(flash|pro)(-preview(-[0-9\-]+)?)?$"),_=>false };
    }
}
