using GTec.Application.AI;
using Microsoft.Extensions.Configuration;
namespace GTec.Infrastructure.Services.AI;
public sealed record AiResolvedKey(string? Value, string Source);
public static class AiApiKeyResolution
{
    public static AiResolvedKey Resolve(IConfiguration configuration, AiProviderConfig p)
    {
        var canonical = AiProviderDefaults.Normalize(p.Code) switch { "OPENAI"=>"OpenAI", "DEEPSEEK"=>"DeepSeek", "GEMINI"=>"Gemini", _=>"" };
        var paths = new[] { p.ApiKeySettingPath, canonical.Length==0 ? "" : canonical+":ApiKey" }.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct().ToArray();
        var names = new[] { p.ApiKeyEnvironmentVariable, canonical.Length==0 ? "" : canonical.ToUpperInvariant()+"_API_KEY" }
            .Concat(paths.Select(x=>x.Replace(":","__"))).Concat(canonical=="DeepSeek" ? new[]{"DEEPSEEK_SECRET"} : Array.Empty<string>())
            .Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct();
        foreach(var name in names)
        {
            var value=Environment.GetEnvironmentVariable(name);
            if(!string.IsNullOrWhiteSpace(value)) return new(value.Trim(),"Environment");
        }
        foreach(var path in paths)
        {
            var value=configuration[path];
            if(string.IsNullOrWhiteSpace(value))continue;
            var source="IConfiguration";
            if(configuration is IConfigurationRoot root)
            {
                var winner=root.Providers.Reverse().FirstOrDefault(x=>x.TryGet(path,out var v)&&!string.IsNullOrWhiteSpace(v));
                var info=winner?.ToString()??"";
                source=info.Contains("secrets.json",StringComparison.OrdinalIgnoreCase)?"UserSecrets":
                    info.Contains("appsettings.Local",StringComparison.OrdinalIgnoreCase)||info.Contains("appsettings.Development",StringComparison.OrdinalIgnoreCase)?"LocalConfig":
                    info.Contains("EnvironmentVariables",StringComparison.OrdinalIgnoreCase)?"Environment":"IConfiguration";
            }
            return new(value.Trim(),source);
        }
        return new(null,"Missing");
    }
    public static string? ByCode(IConfiguration configuration,string code) => Resolve(configuration,AiProviderDefaults.Create(code,configuration)).Value;
}
