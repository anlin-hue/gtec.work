using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 共用資產維修單。保存報修、開始維修、完成或取消的完整流程與稽核紀錄。
    /// </summary>
    public class AssetMaintenance
    {
        public int Id { get; set; }
        public int AssetId { get; set; }
        public string StatusCode { get; set; } = "REQUESTED";

        public DateTime ReportedDate { get; set; }
        public string FaultDescription { get; set; } = string.Empty;
        public int? VendorId { get; set; }
        public decimal? EstimatedCost { get; set; }
        public decimal? ActualCost { get; set; }
        public string? Remarks { get; set; }

        public DateTime? StartedDate { get; set; }
        public string? StartRemarks { get; set; }
        public DateTime? CompletedDate { get; set; }
        public string? RepairDescription { get; set; }
        public string? CompletionResult { get; set; }
        public string? CompleteRemarks { get; set; }
        public DateTime? CancelledDate { get; set; }
        public string? CancelReason { get; set; }

        public int? StartMovementId { get; set; }
        public int? CompleteMovementId { get; set; }

        public long? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public long? StartedBy { get; set; }
        public DateTime? StartedAt { get; set; }
        public long? CompletedBy { get; set; }
        public DateTime? CompletedAt { get; set; }
        public long? CancelledBy { get; set; }
        public DateTime? CancelledAt { get; set; }

        public Asset? Asset { get; set; }
        public Vendor? Vendor { get; set; }
        public AssetMovement? StartMovement { get; set; }
        public AssetMovement? CompleteMovement { get; set; }
    }
}
