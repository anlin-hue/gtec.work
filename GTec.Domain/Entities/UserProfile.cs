using GTec.Domain.Identity;

namespace GTec.Domain.Entities
{
    public class UserProfile
    {
        // AspNetUsers.Id，ASP.NET Identity 預設為 string / nvarchar(450)。
        public string UserId { get; set; } = null!;

        // 對應公司員工主檔；未完成 GWS 同步或待審核時允許暫時為 null。
        public int? EmployeeId { get; set; }

        // 系統內顯示名稱覆寫；未設定時以 Employee.DisplayName 或 AspNetUsers.Email 顯示。
        public string? DisplayNameOverride { get; set; }

        // 系統頭像，可儲存 Google picture 或內部上傳圖片 URL。
        public string? AvatarUrl { get; set; }

        // 使用者偏好語系，例如 zh-TW、en-US。
        public string? PreferredLanguage { get; set; }

        // 系統帳號是否啟用；不同於 Employee.IsActive 的在職狀態。
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public User? User { get; set; }
        public Employee? Employee { get; set; }
    }
}
