using System;

namespace GTec.Domain.Entities
{
    public class StatusLog
    {
        public int Id { get; set; }

        /// <summary>
        /// 單據類型，例如 PR、PROJECT、CONTRACT。
        /// </summary>
        public string DocType { get; set; } = null!;

        /// <summary>
        /// 單據主檔 Id。
        /// </summary>
        public int DocId { get; set; }

        /// <summary>
        /// 異動前狀態。
        /// </summary>
        public string OldStatus { get; set; } = null!;

        /// <summary>
        /// 異動後狀態。
        /// </summary>
        public string NewStatus { get; set; } = null!;

        /// <summary>
        /// 執行動作，例如 CreateDraft、UpdateDraft、Submit、Approve、Reject、Cancel、Close。
        /// </summary>
        public string? Action { get; set; }

        /// <summary>
        /// 流程關卡名稱，例如 申請人、部門主管、採購、會計、財務、總經理。
        /// </summary>
        public string? StepName { get; set; }

        /// <summary>
        /// 異動人員 Id。
        /// </summary>
        public string? ChangedById { get; set; }

        /// <summary>
        /// 異動人員名稱快照。
        /// </summary>
        public string? ChangedByName { get; set; }

        /// <summary>
        /// 異動時間。
        /// </summary>
        public DateTime ChangedAt { get; set; }

        /// <summary>
        /// 備註、簽核意見、退回原因或作廢原因。
        /// </summary>
        public string? Remark { get; set; }
    }
}
