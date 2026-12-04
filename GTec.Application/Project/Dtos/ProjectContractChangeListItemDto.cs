using System;

namespace GTec.Application.Project.Dtos
{
    public class ProjectContractChangeListItemDto
    {
        public int Id { get; set; }
        public int ProjectContractId { get; set; }
        public int ProjectId { get; set; }
        public string ProjectNo { get; set; } = string.Empty;
        public string ProjectNameCN { get; set; } = string.Empty;
        public string ContractNo { get; set; } = string.Empty;
        public string ContractName { get; set; } = string.Empty;
        public string ContractTypeCode { get; set; } = string.Empty;
        public string ContractTypeName { get; set; } = string.Empty;
        public string? CurrencySymbol { get; set; }
        public string ChangeNo { get; set; } = string.Empty;
        public string ChangeTypeCode { get; set; } = string.Empty;
        public string ChangeTypeName { get; set; } = string.Empty;
        public DateTime? ChangeDate { get; set; }
        public decimal ChangeAmount { get; set; }
        public decimal SignedChangeAmount { get; set; }
        public decimal? OriginalContractAmount { get; set; }
        public decimal? NewContractAmount { get; set; }
        public bool HasChangeApplication { get; set; }
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
