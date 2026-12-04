namespace GTec.Application.Procurement.PR.Dtos
{
    public class PurchaseRequestListItemDto
    {
        public int Id { get; set; }
        public string PRNumber { get; set; } = default!;
        public DateTime RequestDate { get; set; }

        public int? ProjectId { get; set; }
        public string ProjectCode { get; set; } = default!;
        public string ProjectName { get; set; } = default!;

        public string CompanyName { get; set; } = default!;
        public string RequestedByUserId { get; set; } = string.Empty;
        public string RequestedByUserName { get; set; } = default!;
        public bool CanEdit { get; set; }

        public string Status { get; set; } = default!;
        public string StatusDisplayName { get; set; } = default!;

        public decimal? TotalAmount { get; set; }
    }
}
