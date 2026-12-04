using GTec.Application.Settings; // 確保 using 我們在步驟一建立的 MailSettings
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Mail; // 確保 using System.Net.Mail

namespace GTec.Infrastructure.Services.Mail
{
    /// <summary>
    /// 實作 IEmailSender 介面，處理所有系統郵件發送作業。
    /// </summary>
    public class EmailSender : IEmailSender
    {
        // 這是從 appsettings.json 讀取設定的物件
        private readonly MailSettings _mailSettings;
        private readonly ILogger<EmailSender> _logger;

        // 透過 DI 注入 MailSettings 和 Logger
        public EmailSender(IOptions<MailSettings> mailSettings, ILogger<EmailSender> logger)
        {
            _mailSettings = mailSettings.Value;
            _logger = logger;
        }

        /// <summary>
        /// 執行非同步郵件發送。
        /// </summary>
        public async Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            // *** 修正點：必須從 _mailSettings 實例中讀取屬性 ***
            // 這是 GWS 驗證帳號 (admin@gtecsi.com.tw)
            var smtpUser = _mailSettings.SmtpUsername;
            // 這是 16 碼應用程式密碼
            var smtpPass = _mailSettings.SenderPassword;

            // 檢查 appsettings.json 是否有填寫
            if (string.IsNullOrEmpty(smtpUser) || string.IsNullOrEmpty(smtpPass))
            {
                _logger.LogError("SMTP 憑證遺失。請檢查 appsettings.json 中的 SmtpUsername 和 SenderPassword。");
                throw new InvalidOperationException("SMTP 憑證設定遺失，無法發送郵件。");
            }

            try
            {
                // 1. 建立寄件人 MailAddress (使用別名 no-reply@gtecsi.com.tw)
                var fromAddress = new MailAddress(_mailSettings.SenderEmail, _mailSettings.SenderName);

                // 2. 建立收件人
                var toAddress = new MailAddress(email);

                // 3. 建立 SmtpClient 物件
                var smtpClient = new SmtpClient
                {
                    Host = _mailSettings.SmtpHost,
                    Port = _mailSettings.SmtpPort,
                    EnableSsl = _mailSettings.EnableSsl, // 這會自動處理 STARTTLS
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    UseDefaultCredentials = false,

                    // 4. 設定驗證憑證 (使用 admin 帳號和應用程式密碼)
                    Credentials = new NetworkCredential(smtpUser, smtpPass)
                };

                // 5. 建立郵件訊息並發送
                using (var message = new MailMessage(fromAddress, toAddress)
                {
                    Subject = subject,
                    Body = htmlMessage,
                    IsBodyHtml = true // 確保 Identity 的 HTML 郵件能正確顯示
                })
                {
                    await smtpClient.SendMailAsync(message);
                }

                _logger.LogInformation($"郵件成功寄出: 主旨='{subject}', 收件人='{email}'。");
            }
            catch (SmtpException smtpEx)
            {
                // 特別捕捉 SMTP 錯誤 (例如密碼錯誤 5.7.14)
                _logger.LogError(smtpEx, $"SMTP 錯誤 (StatusCode: {smtpEx.StatusCode}): {smtpEx.Message}.");
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"郵件寄送失敗: 主旨='{subject}', 收件人='{email}'。");
                throw;
            }
        }
    }
}