namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetDisposalDetailsDto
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
        public DateTime RequestedDate { get; set; }
        public string DisposalReason { get; set; } = string.Empty;
        public string DisposalMethod { get; set; } = string.Empty;
        public decimal? ResidualValue { get; set; }
        public decimal? SaleAmount { get; set; }
        public int? VendorId { get; set; }
        public string? VendorName { get; set; }
        public string? Remarks { get; set; }
        public DateTime? DisposalDate { get; set; }
        public string? ConfirmationRemarks { get; set; }
        public DateTime? CancelledDate { get; set; }
        public string? CancelReason { get; set; }
        public int? RetireMovementId { get; set; }
        public int? DisposeMovementId { get; set; }
        public long? CreatedBy { get; set; }
        public string? CreatedByName { get; set; }
        public DateTime CreatedAt { get; set; }
        public long? ConfirmedBy { get; set; }
        public string? ConfirmedByName { get; set; }
        public DateTime? ConfirmedAt { get; set; }
        public long? CancelledBy { get; set; }
        public string? CancelledByName { get; set; }
        public DateTime? CancelledAt { get; set; }
    }
}
