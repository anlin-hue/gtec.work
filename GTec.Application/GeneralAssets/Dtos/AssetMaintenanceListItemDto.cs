namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetMaintenanceListItemDto
    {
        public int Id { get; set; }
        public int AssetId { get; set; }
        public string AssetDomainCode { get; set; } = string.Empty;
        public string AssetNo { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string? ComputerName { get; set; }
        public string StatusCode { get; set; } = string.Empty;
        public string StatusName { get; set; } = string.Empty;
        public DateTime ReportedDate { get; set; }
        public DateTime? StartedDate { get; set; }
        public DateTime? CompletedDate { get; set; }
        public string FaultDescription { get; set; } = string.Empty;
        public string? VendorName { get; set; }
        public decimal? EstimatedCost { get; set; }
        public decimal? ActualCost { get; set; }
        public long? CreatedBy { get; set; }
        public string? CreatedByName { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
