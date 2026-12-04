namespace GTec.Application.Masters.Dtos
{
    public class UnitListFilterDto
    {
        public string? Keyword { get; set; }
        public string? Category { get; set; }
        public bool? IsAutoCreated { get; set; }
        public bool? IsActive { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
