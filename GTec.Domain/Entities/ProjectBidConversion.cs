namespace GTec.Domain.Entities
{
    public class ProjectBidConversion
    {
        public int Id { get; set; }
        public int BidProjectId { get; set; }
        public int FormalProjectId { get; set; }
        public string BidProjectNo { get; set; } = null!;
        public string FormalProjectNo { get; set; } = null!;
        public DateTime ConvertedAt { get; set; }
        public long? ConvertedById { get; set; }
        public string? ConversionNote { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public long? CreatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public long? UpdatedById { get; set; }

        public Project? BidProject { get; set; }
        public Project? FormalProject { get; set; }
    }
}
