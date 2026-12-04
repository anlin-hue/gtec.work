using System;

namespace GTec.Application.Common.Models
{
    public class StatusLogCreateDto
    {
        /// <summary>
        /// 單據類型，例如 PR、PROJECT、CONTRACT、PAYMENT。
        /// </summary>
        public string DocType { get; set; } = null!;

        /// <summary>
        /// 單據主檔 Id。
        /// </summary>
        public int DocId { get; set; }

        /// <summary>
        /// 異動前狀態。建立單據時可為空字串或 null。
        /// </summary>
        public string? OldStatus { get; set; }

        /// <summary>
        /// 異動後狀態。
        /// </summary>
        public string NewStatus { get; set; } = null!;

        /// <summary>
        /// 執行動作，例如 CreateDraft、Submit、Approve、Reject、Cancel、Close。
        /// </summary>
        public string? Action { get; set; }

        /// <summary>
        /// 流程關卡名稱，例如 申請人、部門主管、採購、會計、財務、總經理。
        /// </summary>
        public string? StepName { get; set; }

        /// <summary>
        /// 異動人員 Id，通常為 AspNetUsers.Id。
        /// </summary>
        public string? ChangedById { get; set; }

        /// <summary>
        /// 異動人員名稱快照。若未提供，Service 會嘗試由 UserProfile / AspNetUsers 取得。
        /// </summary>
        public string? ChangedByName { get; set; }

        /// <summary>
        /// 備註、簽核意見、退回原因或作廢原因。
        /// </summary>
        public string? Remark { get; set; }

        /// <summary>
        /// 指定異動時間。若未提供，Service 使用 DateTime.UtcNow。
        /// </summary>
        public DateTime? ChangedAtUtc { get; set; }
    }
}
