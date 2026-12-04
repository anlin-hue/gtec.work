using System.Text.Json.Serialization;

namespace GTec.Procurix.Web.Areas.Project.Models;

public sealed class BidAgentAnalyzeResultViewModel
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public Guid? WorkspaceId { get; set; }
    public int FileCount { get; set; }
    public long DurationMilliseconds { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public decimal? EstimatedTwdCost { get; set; }
    public string? Model { get; set; }
    public bool GenerateCostAnalysis { get; set; }
    public bool CanGenerateCostAnalysis { get; set; }
    public string CostAnalysisReadiness { get; set; } = BidAgentCostAnalysisReadiness.Insufficient;
    public List<string> MissingInformation { get; set; } = new();
    public string CaseTypeCode { get; set; } = BidAgentCaseTypes.Other;
    public string CaseTypeName { get; set; } = "其他";
    public int CompletenessScore { get; set; }
    public int ExtractionCompletenessScore { get; set; }
    public int BusinessReadinessScore { get; set; }
    public int RequiredFieldCount { get; set; }
    public int CompletedRequiredFieldCount { get; set; }
    public int ApplicableFieldCount { get; set; }
    public int CompletedApplicableFieldCount { get; set; }
    public int RetryCount { get; set; }
    public List<string> MissingBidFields { get; set; } = new();

    // 456: deterministic + Gemini cross validation for bid cost analysis.
    public BidAgentValidationSummaryViewModel? CostAnalysisValidation { get; set; }
    public BidAgentGeminiValidationViewModel? GeminiValidation { get; set; }

    // 420: file manifest / extraction diagnostics for large and nested tender packages.
    public long OriginalUploadBytes { get; set; }
    public long ExpandedBytes { get; set; }
    public int ManifestFileCount { get; set; }
    public int SupportedFileCount { get; set; }
    public int ParsedFileCount { get; set; }
    public int SkippedFileCount { get; set; }
    public int FailedFileCount { get; set; }
    public int ArchiveFileCount { get; set; }
    public int ArchiveOpenedCount { get; set; }
    public int NestedArchiveCount { get; set; }
    public int ImageFileCount { get; set; }
    public int VisionPageCount { get; set; }
    public long ExtractedTextCharacters { get; set; }
    public long AgentTextCharacters { get; set; }
    public bool AgentTextTruncated { get; set; }
    public int AgentRoundCount { get; set; }
    public bool AgentProcessingCompleted { get; set; }
    public List<string> ExtractionWarnings { get; set; } = new();
    public List<BidAgentManifestItemViewModel> FileManifest { get; set; } = new();

    // 425: retrieval / error diagnostics for large tender RAG flow.
    public int RetrievalTotalChunks { get; set; }
    public int RetrievalSelectedChunks { get; set; }
    public long RetrievalCharacters { get; set; }
    public string? RetrievalQuerySummary { get; set; }
    public bool RetrievalCompleted { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorStage { get; set; }
    public int? ErrorRound { get; set; }
    public int? HttpStatusCode { get; set; }
    public string? RequestId { get; set; }
    public string? FinishReason { get; set; }
    public string? DiagnosticPreview { get; set; }
}

public sealed class BidAgentManifestItemViewModel
{
    public string Path { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Status { get; set; } = string.Empty;
    public long ExtractedCharacters { get; set; }
    public string? Note { get; set; }
}

public sealed class BidAgentAnalysisEnvelope
{
    [JsonPropertyName("bid")]
    public BidAgentDraftDto Bid { get; set; } = new();

    [JsonPropertyName("costAnalysis")]
    public BidAgentCostAnalysisDraftDto CostAnalysis { get; set; } = new();
}

public static class BidAgentCaseTypes
{
    public const string GovernmentConstruction = "GOVERNMENT_CONSTRUCTION";
    public const string GovernmentGoods = "GOVERNMENT_GOODS";
    public const string GovernmentServices = "GOVERNMENT_SERVICES";
    public const string PrivateConstruction = "PRIVATE_CONSTRUCTION";
    public const string EquipmentProcurement = "EQUIPMENT_PROCUREMENT";
    public const string MaterialProcurement = "MATERIAL_PROCUREMENT";
    public const string MaintenanceService = "MAINTENANCE_SERVICE";
    public const string ConsultingService = "CONSULTING_SERVICE";
    public const string GeneralRfq = "GENERAL_RFQ";
    public const string Other = "OTHER";
}

public sealed class BidAgentDraftDto
{
    public string? CaseType { get; set; }
    public string? BidNo { get; set; }
    public string? BidName { get; set; }
    public string? ProjectNameCN { get; set; }
    public string? ProjectDescription { get; set; }
    public string? TenderAgency { get; set; }
    public string? OwnerName { get; set; }
    public string? CustomerName { get; set; }
    public DateTime? BidDate { get; set; }
    public DateTime? BidDueDate { get; set; }
    public DateTime? BidOpeningDate { get; set; }
    public decimal? BidAmount { get; set; }
    public string? Country { get; set; }
    public string? City { get; set; }
    public string? District { get; set; }
    public string? Address { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? ProjectItemSummary { get; set; }
    public Dictionary<string, decimal?> Confidence { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public static class BidAgentCostAnalysisReadiness
{
    public const string Complete = "COMPLETE";
    public const string Draftable = "DRAFTABLE";
    public const string Insufficient = "INSUFFICIENT";

    public static string Normalize(string? value, bool legacyCanGenerate = false)
    {
        var normalized = (value ?? string.Empty).Trim().ToUpperInvariant();
        return normalized switch
        {
            Complete => Complete,
            Draftable => Draftable,
            Insufficient => Insufficient,
            _ => legacyCanGenerate ? Complete : Insufficient
        };
    }

    public static bool CanCreateDraft(string? value)
        => Normalize(value) is Complete or Draftable;
}

public sealed class BidAgentCostAnalysisDraftDto
{
    public bool CanGenerate { get; set; }
    public string Readiness { get; set; } = BidAgentCostAnalysisReadiness.Insufficient;
    public decimal? EstimatedCostAmount { get; set; }
    public decimal? QuotationAmount { get; set; }
    public string? Summary { get; set; }
    public string? Assumptions { get; set; }
    public List<string> MissingInformation { get; set; } = new();
    public List<BidAgentCostItemDraftDto> Items { get; set; } = new();
    // 430: raw tender BOQ detail is kept separately from cost-analysis working items.
    public List<BidAgentBoqItemDraftDto> BoqItems { get; set; } = new();
}

public sealed class BidAgentBoqItemDraftDto
{
    public string? ItemNo { get; set; }
    public string? RefItemCode { get; set; }
    public string? SourceItemKey { get; set; }
    public string? ItemKind { get; set; }
    public string? PricingType { get; set; }
    public string? StructureType { get; set; }
    public string? Specification { get; set; }
    public string? SourceReference { get; set; }
    public string? ItemName { get; set; }
    public string? Unit { get; set; }
    public decimal? Quantity { get; set; }
    public string? Remark { get; set; }
    public string? SourceFile { get; set; }

    // 461：保留 PCCES 原始階層，供工程成本分類與驗算使用；不是分包包件。
    public string? CostCategory { get; set; }
    public string? HierarchyPath { get; set; }
}

public sealed class BidAgentCostItemDraftDto
{
    public string? ItemName { get; set; }
    public string? Unit { get; set; }
    public decimal? Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
    public decimal? EstimatedAmount { get; set; }
    public string? Category { get; set; }

    // 332: adaptive sourcing / product-selection research.
    // Not every cost item is a physical product, so SelectionType indicates
    // whether the Agent selected a product, market rate, service rate, etc.
    public string? SelectionType { get; set; }
    public string? SuggestedBrand { get; set; }
    public string? SuggestedModel { get; set; }
    public string? Specification { get; set; }
    public string? ComplianceStatus { get; set; }
    public string? PriceSourceName { get; set; }
    public string? PriceSourceUrl { get; set; }
    public string? PriceCheckedAt { get; set; }
    public string? AlternativeProductsJson { get; set; }
    public string? SourcesJson { get; set; }

    public string? SourceReference { get; set; }
    public string? Notes { get; set; }

    // 435: BOQ mapping is decided during the initial tender analysis, not guessed later.
    public List<string> BoqItemNos { get; set; } = new();
    public List<string> BoqRefItemCodes { get; set; } = new();
    // PCCES itemKey 作為沒有 itemNo/refItemCode 時的穩定技術鍵。
    public List<string> BoqSourceItemKeys { get; set; } = new();
}

public sealed class BidAgentCostItemResearchRequest
{
    public int ProjectId { get; set; }
    public string? ResearchMode { get; set; }
    public string? ItemName { get; set; }
    public string? Unit { get; set; }
    public decimal? Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
    public string? Category { get; set; }
    public string? SourceReference { get; set; }
    public string? Notes { get; set; }
    public string? SelectionType { get; set; }
    public string? SuggestedBrand { get; set; }
    public string? SuggestedModel { get; set; }
    public string? Specification { get; set; }
    public string? OriginalSpecification { get; set; }
    public string? UserSupplementalInstruction { get; set; }
    public string? ComplianceStatus { get; set; }
    public string? PriceSourceName { get; set; }
    public string? PriceSourceUrl { get; set; }
    public string? PriceCheckedAt { get; set; }
    public string? AlternativeProductsJson { get; set; }
    public string? SourcesJson { get; set; }
    public List<BidAgentExistingSelectionDto> ExistingSelections { get; set; } = new();
}

public sealed class BidAgentExistingSelectionDto
{
    public string? ItemName { get; set; }
    public string? Brand { get; set; }
    public string? Model { get; set; }
    public string? Specification { get; set; }
    public string? ComplianceStatus { get; set; }
    public decimal? UnitPrice { get; set; }
}

public sealed class BidAgentWorkspaceRecord
{
    public Guid Id { get; set; }
    public string DraftJson { get; set; } = "{}";
    public string CostAnalysisJson { get; set; } = "{}";
    public bool GenerateCostAnalysis { get; set; }
    public string Status { get; set; } = "READY";
    public long DurationMilliseconds { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public decimal? EstimatedTwdCost { get; set; }
    public string? Model { get; set; }
}


public sealed class BidAgentValidationSummaryViewModel
{
    public int CostItemCount { get; set; }
    public int CostCategoryCount { get; set; }
    public int BoqItemCount { get; set; }
    public int EligibleBoqItemCount { get; set; }
    public int MappedBoqItemCount { get; set; }
    public int UnmappedBoqItemCount { get; set; }
    public decimal CoveragePercent { get; set; }
    public int DuplicateCostItemCount { get; set; }
    public int DuplicateBoqMappingCount { get; set; }
    public int QuantityMismatchCount { get; set; }
    public List<string> Warnings { get; set; } = new();
}

public sealed class BidAgentGeminiValidationViewModel
{
    public bool Enabled { get; set; }
    public bool Success { get; set; }
    public string? Model { get; set; }
    public string? RiskLevel { get; set; }
    public string? Summary { get; set; }
    public List<string> Warnings { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public long ThinkingTokens { get; set; }
    public decimal? EstimatedUsdCost { get; set; }
    public decimal? EstimatedTwdCost { get; set; }
    public string? ErrorMessage { get; set; }
}
