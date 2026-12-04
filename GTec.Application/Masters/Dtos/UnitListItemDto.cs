namespace GTec.Application.Masters.Dtos
{
    public class UnitListItemDto
    {
        public int Id { get; set; }
        public string UnitCode { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public string DisplaySymbol { get; set; } = string.Empty;
        public string? Category { get; set; }
        public bool IsAutoCreated { get; set; }
        public string? CreatedSource { get; set; }
        public bool IsActive { get; set; }
    }
}
