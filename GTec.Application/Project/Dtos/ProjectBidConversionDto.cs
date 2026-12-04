using System;

namespace GTec.Application.Project.Dtos
{
    public class ProjectBidConversionDto
    {
        public int Id { get; set; }
        public int BidProjectId { get; set; }
        public int FormalProjectId { get; set; }
        public string BidProjectNo { get; set; } = string.Empty;
        public string BidProjectNameCN { get; set; } = string.Empty;
        public string FormalProjectNo { get; set; } = string.Empty;
        public string FormalProjectNameCN { get; set; } = string.Empty;
        public DateTime ConvertedAt { get; set; }
        public long? ConvertedById { get; set; }
        public string? ConversionNote { get; set; }
        public bool IsActive { get; set; }
    }
}
