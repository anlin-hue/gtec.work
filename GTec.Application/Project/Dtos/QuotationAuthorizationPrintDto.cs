namespace GTec.Application.Project.Dtos
{
    public sealed class QuotationAuthorizationPrintDto
    {
        public int FormId { get; set; }
        public int ProjectId { get; set; }
        public string FormNo { get; set; } = string.Empty;
        public int VersionNo { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
        public string BidNo { get; set; } = string.Empty;
        public string BidName { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string TenderAgency { get; set; } = string.Empty;
        public string ProjectManagerName { get; set; } = string.Empty;

        public string City { get; set; } = string.Empty;
        public string District { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;

        public DateTime? BidDate { get; set; }
        public DateTime? BidDueDate { get; set; }
        public DateTime? BidOpeningDate { get; set; }
        public decimal? QuotationAmount { get; set; }
        public string CurrencyName { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public DateTime GeneratedAt { get; set; }
        public bool AutoPrint { get; set; }
    }
}
