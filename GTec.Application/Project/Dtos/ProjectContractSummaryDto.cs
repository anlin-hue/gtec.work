namespace GTec.Application.Project.Dtos
{
    public class ProjectContractSummaryDto
    {
        public int ProjectId { get; set; }
        public int TotalCount { get; set; }
        public int ActiveCount { get; set; }
        public int OwnerContractCount { get; set; }
        public int SubcontractCount { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal ContractAmount { get; set; }
        public decimal ChangeAmount { get; set; }
        public decimal BilledAmount { get; set; }
        public decimal OwnerContractAmount { get; set; }
        public decimal SubcontractAmount { get; set; }
        public decimal OwnerBilledAmount { get; set; }
        public decimal SubcontractValuationAmount { get; set; }
        public int ContractFileCount { get; set; }
        public int DocumentReadyContractCount { get; set; }
        public int DocumentPartialContractCount { get; set; }
        public int DocumentMissingContractCount { get; set; }
    }
}
