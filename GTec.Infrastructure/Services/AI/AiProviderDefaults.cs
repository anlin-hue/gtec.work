using GTec.Application.AI;
using Microsoft.Extensions.Configuration;
namespace GTec.Infrastructure.Services.AI;
public static class AiProviderDefaults
{
    public static string Normalize(string? code) => (code ?? "").Trim().ToUpperInvariant() switch
    { "CHATGPT" or "OPENAI / CHATGPT" => "OPENAI", "GOOGLE" => "GEMINI", var x => x };
    private static string Value(IConfiguration c, string key, string fallback) => string.IsNullOrWhiteSpace(c[key]) ? fallback : c[key]!.Trim();
    public static AiProviderConfig Create(string code, IConfiguration c)
    {
        var p = Normalize(code) switch
        {
            "OPENAI" => new AiProviderConfig("OPENAI", "OpenAI / ChatGPT", Value(c,"OpenAI:LabModel",Value(c,"OpenAI:Model","gpt-5.6-terra")), Value(c,"OpenAI:BaseUrl","https://api.openai.com/v1"), true,false,20,true,true,90,2m,.2m,12m,"OpenAI:ApiKey","OPENAI_API_KEY","657 Fix01; API key is never stored in DB."),
            "DEEPSEEK" => new AiProviderConfig("DEEPSEEK","DeepSeek", Value(c,"DeepSeek:BidAgentModel",Value(c,"DeepSeek:ChatModel","deepseek-chat")),Value(c,"DeepSeek:BaseUrl","https://api.deepseek.com"),true,true,10,true,true,90,.44m,.014m,1.32m,"DeepSeek:ApiKey","DEEPSEEK_API_KEY","657 Fix01; preserve module-specific models."),
            "GEMINI" => new AiProviderConfig("GEMINI","Gemini",Value(c,"Gemini:Model","gemini-3.5-flash"),Value(c,"Gemini:BaseUrl","https://generativelanguage.googleapis.com/v1beta"),true,false,30,true,true,90,c.GetValue<decimal?>("AiPricing:Gemini35FlashInputPer1MUsd"),null,c.GetValue<decimal?>("AiPricing:Gemini35FlashOutputPer1MUsd"),"Gemini:ApiKey","GEMINI_API_KEY","657 Fix01; prices follow configured model."),
            _ => throw new ArgumentException("Unknown provider",nameof(code))
        };
        p.SupportsVision = p.Code is "OPENAI" or "GEMINI";
        p.Enabled = c.GetValue<bool?>(p.Code switch { "OPENAI"=>"OpenAI:Enabled", "DEEPSEEK"=>"DeepSeek:Enabled", _=>"Gemini:Enabled" }) ?? true;
        p.TimeoutSeconds = c.GetValue<int?>(p.Code switch { "OPENAI"=>"OpenAI:TimeoutSeconds", "DEEPSEEK"=>"DeepSeek:TimeoutSeconds", _=>"Gemini:TimeoutSeconds" }) ?? 90;
        return p;
    }
}
