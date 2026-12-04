namespace GTec.Application.Project.Dtos
{
    public class ProjectProgressSummaryDto
    {
        public int ProjectId { get; set; }
        public decimal TotalProgressPercent { get; set; }
        public decimal TotalWeightPercent { get; set; }
        public int TotalItemCount { get; set; }
        public int ActiveItemCount { get; set; }
        public int NotStartedItemCount { get; set; }
        public int InProgressItemCount { get; set; }
        public int DelayedItemCount { get; set; }
        public int CompletedItemCount { get; set; }
        public int CancelledItemCount { get; set; }
    }
}
