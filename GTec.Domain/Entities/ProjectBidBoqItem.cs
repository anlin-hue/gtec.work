namespace GTec.Domain.Entities
{
    public class ProjectBidBoqItem
    {
        public long Id { get; set; }
        public int ProjectId { get; set; }
        public int? ProjectWorkflowFormId { get; set; }
        public int SortOrder { get; set; }
        public string? ItemNo { get; set; }
        public string? RefItemCode { get; set; }
        // 462: PCCES <PayItem itemKey> is persisted for stable BOQ 1:1 traceability.
        // Keep this domain property in sync with ProjectsController, EF configuration, and SQL schema.
        public string? SourceItemKey { get; set; }
        public string? ItemKind { get; set; }
        // 491: source and pricing metadata are orthogonal so all tender formats can be represented.
        public string? PricingType { get; set; }
        public string? StructureType { get; set; }
        public string? HierarchyPath { get; set; }
        public string? Specification { get; set; }
        public string? SourceReference { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? Unit { get; set; }
        public decimal? Quantity { get; set; }
        // 466: compile contract for bid-stage BOQ pricing.
        // These properties must remain on the Domain entity because the Web Controller/View
        // reads and writes them directly. DB columns are created by the existing 463/464 SQL.
        public decimal? AdoptedUnitPrice { get; set; }
        public decimal? AdoptedAmount { get; set; }
        public string? PriceInputMode { get; set; }
        public string? PriceSourceType { get; set; }
        public string? PriceSourceName { get; set; }
        public string? PriceSourceReference { get; set; }
        public string? PriceRemark { get; set; }
        public string? Remark { get; set; }
        public string? SourceFile { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public long? CreatedById { get; set; }
        public Project? Project { get; set; }
    }
}
