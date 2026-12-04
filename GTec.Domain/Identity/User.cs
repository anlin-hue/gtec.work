using Microsoft.AspNetCore.Identity;

namespace GTec.Domain.Identity
{
    /// <summary>
    /// 擴展 IdentityUser，作為系統使用者的基礎實體。
    /// TODO: 這裡應該加入所有與業務相關的使用者欄位（如 FullName, DepartmentId 等）。
    /// </summary>
    // 繼承自 IdentityUser，讓 EF Core 知道如何處理這個身份驗證實體
    public class User : IdentityUser
    {
        // 為了與您未來 ER 模型中的 bigint 關聯，我們在這裡預留了空間，
        // 但目前先保持 IdentityUser 的預設結構 (使用 string ID) 確保 Identity 註冊功能正常。

        // 範例：新增一個實際姓名欄位 (可選)
        // public string? FullName { get; set; }

        // 由於我們在 Program.cs 中已經設定 IdentityDbContext<User>，
        // 即使這裡沒有額外欄位，這個類別也必須存在。
    }
}