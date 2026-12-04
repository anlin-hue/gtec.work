namespace GTec.Application.Masters.Dtos
{
    public class CurrencyListFilterDto
    {
        public string? Keyword { get; set; }
        public bool? IsActive { get; set; }
        public string? SortField { get; set; }
        public string? SortDirection { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
