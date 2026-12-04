using Microsoft.EntityFrameworkCore;
namespace GTec.Procurix.Web.Areas.Inventory.Models;

/// <summary>Display labels only: database codes and inventory policies remain unchanged.</summary>
public static class OpeningPresentation
{
    public static string Time(DateTime? value)=>value.HasValue?TimeZoneInfo.ConvertTimeFromUtc(
        DateTime.SpecifyKind(value.Value,DateTimeKind.Utc),TimeZoneInfo.FindSystemTimeZoneById("Asia/Taipei")).ToString("yyyy/MM/dd HH:mm"):"-";
    public static string Validation(string status)=>status switch
    {"Error"=>"需修正","Imported"=>"已匯入","Excluded"=>"已排除","ReadOnly"=>"唯讀",_=>status};
    public static string Decision(string? value)=>value switch
    {"UseExisting"=>"使用既有物料","KeepCurrent"=>"保留目前物料","SameMaterial"=>"指定為同一物料","NotDuplicate"=>"不視為重複","ConfirmedAlias"=>"沿用人工來源對照",_=>value??"尚未確認"};
    public static string Badge(string status)=>status switch
    {"Posted" or "Imported" or "Recognized" or "Valid"=>"kt-badge-success",
     "Warning" or "NeedsReview" or "Reviewing" or "ReadyToPost"=>"kt-badge-warning",
     "Error" or "Blocking"=>"kt-badge-danger",_=>"kt-badge-secondary"};
    public static string Error(Exception error,string fallback)
    {
        if(error is DbUpdateConcurrencyException)return "資料已被其他操作更新，請重新開啟批次／預覽頁面再操作。";
        // Expose only application-owned validation messages, never nested EF/SQL/provider failures.
        for(Exception? current=error;current!=null;current=current.InnerException)
            if(current is not InvalidOperationException || current.Source is not ("GTec.Infrastructure" or "GTec.Procurix.Web"))return fallback;
        return error.Message;
    }
}
