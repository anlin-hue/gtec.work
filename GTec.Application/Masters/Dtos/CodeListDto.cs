namespace GTec.Application.Masters.Dtos
{
    public class CodeListDto
    {
        public int Id { get; set; }
        public string CodeType { get; set; } = string.Empty;
        public string? CodeGroup { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
        public long? CreatedBy { get; set; }
        public DateTime CreatedDate { get; set; }
        public long? LastModifiedBy { get; set; }
        public DateTime? LastModifiedDate { get; set; }
    }
}
