namespace GTec.Application.Settings
{
    /// <summary>
    /// 對應 appsettings.json 中的 "MailSettings" 區塊。
    /// </summary>
    public class MailSettings
    {
        // 確保所有 appsettings.json 中的欄位都已定義
        public string SmtpHost { get; set; } = string.Empty;
        public int SmtpPort { get; set; }
        public bool EnableSsl { get; set; }
        public string SenderName { get; set; } = string.Empty;
        public string SenderEmail { get; set; } = string.Empty;

        /// <summary>
        /// 用於 SMTP 驗證的 GWS 帳號 (例如: admin@gtecsi.com.tw)
        /// </summary>
        public string SmtpUsername { get; set; } = string.Empty;

        /// <summary>
        /// 用於 SMTP 驗證的 16 碼 GWS 應用程式密碼
        /// </summary>
        public string SenderPassword { get; set; } = string.Empty;
    }
}