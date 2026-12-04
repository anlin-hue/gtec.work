namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetMaintenanceDetailsDto
    {
        public int Id { get; set; }
        public int AssetId { get; set; }
        public string AssetDomainCode { get; set; } = string.Empty;
        public string AssetNo { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string? ComputerName { get; set; }
        public string AssetStatusCode { get; set; } = string.Empty;
        public string AssetStatusName { get; set; } = string.Empty;
        public string StatusCode { get; set; } = string.Empty;
        public string StatusName { get; set; } = string.Empty;
        public DateTime ReportedDate { get; set; }
        public string FaultDescription { get; set; } = string.Empty;
        public int? VendorId { get; set; }
        public string? VendorName { get; set; }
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
        public string? CreatedByName { get; set; }
        public DateTime CreatedAt { get; set; }
        public long? StartedBy { get; set; }
        public string? StartedByName { get; set; }
        public DateTime? StartedAt { get; set; }
        public long? CompletedBy { get; set; }
        public string? CompletedByName { get; set; }
        public DateTime? CompletedAt { get; set; }
        public long? CancelledBy { get; set; }
        public string? CancelledByName { get; set; }
        public DateTime? CancelledAt { get; set; }
    }
}
