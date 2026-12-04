namespace GTec.Application.Iso.Dtos
{
    public class IsoRecordDocumentOptionDto
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? ExtraText { get; set; }
        public string DisplayName => string.IsNullOrWhiteSpace(Code) ? Name : $"{Code} {Name}";
    }
}
