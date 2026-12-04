namespace GTec.Domain.Entities
{
    public class Unit
    {
        public int Id { get; set; }
        public string UnitCode { get; set; } = null!;
        public string UnitName { get; set; } = null!;
        public string? DisplaySymbol { get; set; }
        public string? Category { get; set; }
        public string? Aliases { get; set; }
        public bool IsAutoCreated { get; set; }
        public string? OriginalValue { get; set; }
        public string? CreatedSource { get; set; }
        public DateTime? FirstSeenAt { get; set; }
        public int? FirstSeenProjectId { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
