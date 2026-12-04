using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace GTec.Procurix.Web.Infrastructure;

public sealed record AiVisionProvider(string Code,string Name,string Model);
public sealed record AiVisionExecutionResult(string Text,string Provider,string Model,long DurationMs,long InputTokens,long OutputTokens,
    long CachedInputTokens,decimal? CostUsd,decimal? CostTwd,int HttpStatus,string? RequestId);
public interface IAiVisionExecutionService
{
    Task<IReadOnlyList<AiVisionProvider>> ProvidersAsync(CancellationToken ct=default);
    Task<AiVisionExecutionResult> ExecuteAsync(string provider,byte[] image,string contentType,string prompt,string feature,string entityType,string entityId,CancellationToken ct=default);
}
// Shared vision adapter uses the existing AIProvider settings, secrets and AiUsageLogWriter.
// There is no Inventory-specific provider configuration or usage table.
public sealed class AiVisionExecutionService(ApplicationDbContext db,IConfiguration configuration,IHttpClientFactory clients,
    IHttpContextAccessor accessor,ILogger<AiVisionExecutionService> logger,IAiProviderRuntimeResolver resolver):IAiVisionExecutionService
{
    private static readonly JsonSerializerOptions JsonOptions=new(JsonSerializerDefaults.Web){PropertyNameCaseInsensitive=true};
    private static string Normalize(string code)=>GTec.Infrastructure.Services.AI.AiProviderDefaults.Normalize(code);
    private string? Key(AiProviderConfig p)=>resolver.ResolveApiKey(p);
    private async Task<IReadOnlyList<AiProviderConfig>> ConfigsAsync(CancellationToken ct)=>(await resolver.GetVisionProvidersAsync(ct)).Where(x=>(x.Code is "OPENAI" or "GEMINI") && resolver.GetAvailabilityStatus(x,AiCapability.Vision|AiCapability.Structured).Available).ToArray();
    public async Task<IReadOnlyList<AiVisionProvider>> ProvidersAsync(CancellationToken ct=default)
        =>(await ConfigsAsync(ct)).Select(x=>new AiVisionProvider(Normalize(x.Code),x.Name,x.Model)).DistinctBy(x=>x.Code).ToArray();
    private static long Long(JsonElement root,string name)=>root.ValueKind==JsonValueKind.Object&&root.TryGetProperty(name,out var value)&&value.TryGetInt64(out var number)?number:0;
    private static string? Text(JsonElement root,string name)=>root.ValueKind==JsonValueKind.Object&&root.TryGetProperty(name,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString():null;
    public async Task<AiVisionExecutionResult> ExecuteAsync(string provider,byte[] image,string contentType,string prompt,string feature,string entityType,string entityId,CancellationToken ct=default)
    {
        var p=await resolver.GetByCodeAsync(provider,ct);
        var availability=resolver.GetAvailabilityStatus(p,AiCapability.Vision|AiCapability.Structured);
        if(!availability.Available)throw new InvalidOperationException(availability.Reason);
        if(p!.Code is not ("OPENAI" or "GEMINI"))throw new InvalidOperationException("Ai.Runtime.VisionUnsupported");
        if(image.Length==0||image.Length>6*1024*1024||contentType is not ("image/jpeg" or "image/png"))throw new InvalidOperationException("圖片內容或大小不符合辨識限制。");
        var code=Normalize(p.Code);var watch=Stopwatch.StartNew();long input=0,output=0,cached=0;
        decimal? usd=null,twd=null;int? status=null;string? requestId=null;string? failure=null;var success=false;
        try
        {
            var model=p.Model.Trim().Replace("models/","");var base64=Convert.ToBase64String(image);
            using var client=clients.CreateClient();client.Timeout=TimeSpan.FromSeconds(Math.Clamp(p.TimeoutSeconds,5,300));
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(client.Timeout);var callToken=timeout.Token;
            var baseUri=new Uri(p.BaseUrl.TrimEnd('/')+"/",UriKind.Absolute);
            if(baseUri.Scheme!=Uri.UriSchemeHttps)throw new InvalidOperationException("AI Provider Base URL 必須使用 HTTPS。");
            var path=code=="GEMINI"?$"models/{Uri.EscapeDataString(model)}:generateContent":"responses";
            using var request=new HttpRequestMessage(HttpMethod.Post,new Uri(baseUri,path));
            object body;
            if(code=="GEMINI")
            {
                request.Headers.Add("x-goog-api-key",Key(p));
                body=new{contents=new[]{new{role="user",parts=new object[]{new{inlineData=new{mimeType=contentType,data=base64}},new{text=prompt}}}},
                    generationConfig=new{responseMimeType="application/json",maxOutputTokens=16000}};
            }
            else
            {
                request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",Key(p));
                body=new{model,store=false,input=new[]{new{role="user",content=new object[]{new{type="input_text",text=prompt},
                    new{type="input_image",image_url=$"data:{contentType};base64,{base64}",detail="high"}}}},
                    text=new{format=new{type="json_object"}},max_output_tokens=16000};
            }
            request.Content=new StringContent(JsonSerializer.Serialize(body),Encoding.UTF8,"application/json");
            using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,callToken);status=(int)response.StatusCode;
            requestId=response.Headers.TryGetValues("x-request-id",out var values)?values.FirstOrDefault():null;
            // Bounded response avoids unbounded provider output. No request image or secret enters logs.
            await using var responseStream=await response.Content.ReadAsStreamAsync(callToken);using var responseBuffer=new MemoryStream();
            var chunk=new byte[81920];int length;
            while((length=await responseStream.ReadAsync(chunk,callToken))>0)
            {if(responseBuffer.Length+length>4*1024*1024)throw new InvalidOperationException("AI 回應超過大小限制。");await responseBuffer.WriteAsync(chunk.AsMemory(0,length),callToken);}
            var payload=Encoding.UTF8.GetString(responseBuffer.ToArray());
            if(!response.IsSuccessStatusCode)
            {
                // Full provider error only in protected technical logs; UI receives HTTP status.
                logger.LogWarning("Vision adapter {Provider}/{Model} returned HTTP {Status}",code,p.Model,status);
                throw new InvalidOperationException($"AI 服務回傳 HTTP {status}；請確認 Provider、Model、金鑰與額度。");
            }
            using var doc=JsonDocument.Parse(payload);var root=doc.RootElement;var result=new StringBuilder();
            if(code=="GEMINI")
            {
                if(root.TryGetProperty("usageMetadata",out var usage)){input=Long(usage,"promptTokenCount");output=Long(usage,"candidatesTokenCount")+Long(usage,"thoughtsTokenCount");cached=Long(usage,"cachedContentTokenCount");}
                requestId??=Text(root,"responseId");
                if(root.TryGetProperty("candidates",out var candidates)&&candidates.GetArrayLength()>0)
                {
                    var candidate=candidates[0];
                    if(Text(candidate,"finishReason")!="STOP")throw new InvalidOperationException("AI 回應未完整結束或被阻擋；請重新辨識。");
                    foreach(var part in candidate.GetProperty("content").GetProperty("parts").EnumerateArray())
                        if(!part.TryGetProperty("thought",out var thought)||thought.ValueKind!=JsonValueKind.True)result.Append(Text(part,"text"));
                }
            }
            else
            {
                if(root.TryGetProperty("usage",out var usage))
                {input=Long(usage,"input_tokens");output=Long(usage,"output_tokens");if(usage.TryGetProperty("input_tokens_details",out var details))cached=Long(details,"cached_tokens");}
                requestId??=Text(root,"id");
                if(Text(root,"status")!="completed")throw new InvalidOperationException("AI 回應未完成，請重新辨識。");
                foreach(var item in root.GetProperty("output").EnumerateArray())
                    if(item.TryGetProperty("content",out var parts))foreach(var part in parts.EnumerateArray())
                        if(Text(part,"type")=="output_text")result.Append(Text(part,"text"));
            }
            if(result.Length==0)throw new InvalidOperationException("AI 未回傳可辨識的 JSON 候選資料。");
            using(var structured=JsonDocument.Parse(result.ToString()))
                if(!structured.RootElement.TryGetProperty("rows",out var rows)||rows.ValueKind!=JsonValueKind.Array||rows.GetArrayLength() is <1 or >200)
                    throw new InvalidOperationException("AI 回應格式不符或超過每張 200 列；請重新辨識。");
            if(p.InputCostPerMillionUsd.HasValue&&p.OutputCostPerMillionUsd.HasValue&&(cached==0||p.CachedInputCostPerMillionUsd.HasValue))
            {
                usd=(Math.Max(0,input-cached)*p.InputCostPerMillionUsd.Value+cached*(p.CachedInputCostPerMillionUsd??0)+output*p.OutputCostPerMillionUsd.Value)/1000000m;
                var rate=configuration.GetValue<decimal?>("AiPricing:UsdTwdRate");twd=rate.HasValue?usd*rate.Value:null;
            }
            success=true;return new(result.ToString(),code,p.Model,watch.ElapsedMilliseconds,input,output,cached,usd,twd,status.Value,requestId);
        }
        catch(OperationCanceledException) when(!ct.IsCancellationRequested){failure="Ai.Runtime.Timeout";throw new InvalidOperationException(failure);}
        catch(JsonException){failure="Ai.Runtime.InvalidResponse";throw new InvalidOperationException(failure);}
        catch(Exception ex){failure=ex.Message;logger.LogWarning(ex,"Shared vision execution failed: {Provider}/{Model}",code,p.Model);throw;}
        finally
        {
            watch.Stop();
            // Tokens from an incomplete/invalid structured response still represent a billable call.
            if(usd is null&&(input>0||output>0)&&p.InputCostPerMillionUsd.HasValue&&p.OutputCostPerMillionUsd.HasValue&&(cached==0||p.CachedInputCostPerMillionUsd.HasValue))
            {
                usd=(Math.Max(0,input-cached)*p.InputCostPerMillionUsd.Value+cached*(p.CachedInputCostPerMillionUsd??0)+output*p.OutputCostPerMillionUsd.Value)/1000000m;
                var rate=configuration.GetValue<decimal?>("AiPricing:UsdTwdRate");twd=rate.HasValue?usd*rate.Value:null;
            }
            try
            {
                await AiUsageLogWriter.WriteAsync(db,accessor.HttpContext?.User??new System.Security.Claims.ClaimsPrincipal(),code,p.Model,feature,"ImageRecognition",
                    input,output,cached,usd,configuration.GetValue<decimal?>("AiPricing:UsdTwdRate"),twd,watch.ElapsedMilliseconds,success,
                    entityType,entityId,httpStatusCode:status,requestId:requestId,errorMessage:failure,cancellationToken:CancellationToken.None);
            }
            catch(Exception ex){logger.LogError(ex,"Existing AI usage log could not be written");}
        }
    }
}
