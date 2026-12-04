using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace GTec.Domain.Inventory;
public static class MaterialText
{
    public static string Clean(string? text)=>Regex.Replace((text??"").Normalize(NormalizationForm.FormKC),@"\s+"," ").Trim();
    public static string Key(string? text)=>Clean(text).ToUpperInvariant();
    public static string? Optional(string? text)=>Clean(text) is {Length:>0} value?value:null;
    public static string Hash(params string?[] values)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(values.Select(Key)))));
    public static string Snapshot(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    public static decimal Similarity(string? left,string? right)
    {
        var a=Key(left);var b=Key(right);if(a.Length==0||b.Length==0)return 0;if(a==b)return 1;
        if(a.Length<2||b.Length<2)return 0;
        var x=Enumerable.Range(0,a.Length-1).Select(i=>a.Substring(i,2)).ToHashSet(StringComparer.Ordinal);
        var y=Enumerable.Range(0,b.Length-1).Select(i=>b.Substring(i,2)).ToHashSet(StringComparer.Ordinal);
        return 2m*x.Count(y.Contains)/(x.Count+y.Count);
    }
    public static string RiskText(string risk)=>risk switch{"High"=>"高度疑似／高風險","Possible"=>"可能重複",_=>"無明顯重複"};
}
