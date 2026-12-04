namespace GTec.Application.Procurement.PR.Dtos
{
    public class PurchaseRequestListFilterDto
    {
        public int? ProjectId { get; set; }
        public int? CompanyId { get; set; }

        public DateTime? RequestDateFrom { get; set; }
        public DateTime? RequestDateTo { get; set; }

        public string? Status { get; set; }
        public string? Keyword { get; set; }

        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
