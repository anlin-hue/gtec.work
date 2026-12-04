namespace GTec.Domain.Entities
{
    public class ProjectBidCostItemBoqItem
    {
        public long Id { get; set; }
        public int ProjectId { get; set; }
        public int ProjectWorkflowFormId { get; set; }
        public int CostItemIndex { get; set; }
        public long BoqItemId { get; set; }
        public decimal? AllocatedQuantity { get; set; }
        public DateTime CreatedAt { get; set; }
        public long? CreatedById { get; set; }
        public Project? Project { get; set; }
        public ProjectWorkflowForm? ProjectWorkflowForm { get; set; }
        public ProjectBidBoqItem? BoqItem { get; set; }
    }
}
