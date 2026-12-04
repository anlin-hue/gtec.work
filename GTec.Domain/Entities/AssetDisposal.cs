using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 共用資產報廢申請。保存申請、確認報廢或取消的完整流程與稽核紀錄。
    /// </summary>
    public class AssetDisposal
    {
        public int Id { get; set; }
        public int AssetId { get; set; }
        public string StatusCode { get; set; } = "REQUESTED";

        public DateTime RequestedDate { get; set; }
        public string DisposalReason { get; set; } = string.Empty;
        public string DisposalMethod { get; set; } = string.Empty;
        public decimal? ResidualValue { get; set; }
        public decimal? SaleAmount { get; set; }
        public int? VendorId { get; set; }
        public string? Remarks { get; set; }

        public DateTime? DisposalDate { get; set; }
        public string? ConfirmationRemarks { get; set; }
        public DateTime? CancelledDate { get; set; }
        public string? CancelReason { get; set; }

        public int? RetireMovementId { get; set; }
        public int? DisposeMovementId { get; set; }

        public long? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public long? ConfirmedBy { get; set; }
        public DateTime? ConfirmedAt { get; set; }
        public long? CancelledBy { get; set; }
        public DateTime? CancelledAt { get; set; }

        public Asset? Asset { get; set; }
        public Vendor? Vendor { get; set; }
        public AssetMovement? RetireMovement { get; set; }
        public AssetMovement? DisposeMovement { get; set; }
    }
}
