using System.ComponentModel.DataAnnotations;

namespace GTec.Application.AgentTools;

public static class VendorDiscoveryConstants
{
    public const string Permission = "AgentTools.VendorDiscovery.Use";
    public const string ManageAllPermission = "AgentTools.VendorDiscovery.ManageAll";
    public const string FeatureCode = "VENDOR_DISCOVERY";
}

public sealed class VendorDiscoveryEditDto
{
    public int? Id { get; set; }
    public string? SearchNo { get; set; }
    [Required, StringLength(200)] public string RequirementName { get; set; } = string.Empty;
    [StringLength(100)] public string? CostCategory { get; set; }
    [StringLength(4000)] public string? RequirementDescription { get; set; }
    public decimal? Quantity { get; set; }
    [StringLength(300)] public string? ServiceArea { get; set; }
    [StringLength(1000)] public string? PreferredBrands { get; set; }
    [StringLength(2000)] public string? ExclusionConditions { get; set; }
    [Range(5, 20)] public int CandidateCount { get; set; } = 10;
    public bool AllowOverseas { get; set; }
    public int? ProjectId { get; set; }
    [StringLength(8000)] public string? NaturalLanguageInput { get; set; }
    public string? ParserResultJson { get; set; }
    public string? ConfirmedSpecificationJson { get; set; }
    public bool IsParserResultManuallyModified { get; set; }
    public List<VendorDiscoverySpecificationDto> Specifications { get; set; } = new();
}

public sealed class VendorDiscoverySpecificationDto
{
    public int? Id { get; set; }
    [Required, StringLength(1000)] public string Specification { get; set; } = string.Empty;
    [RegularExpression("Required|Normal|Bonus")] public string Type { get; set; } = "Normal";
    public int SortOrder { get; set; }
    public bool IsManuallyModified { get; set; }
}

public sealed class VendorDiscoveryExecutionSnapshot
{
    public string RequirementName { get; set; } = string.Empty;
    public string? CostCategory { get; set; }
    public string? RequirementDescription { get; set; }
    public decimal? Quantity { get; set; }
    public string? ServiceArea { get; set; }
    public string? PreferredBrands { get; set; }
    public string? ExclusionConditions { get; set; }
    public int CandidateCount { get; set; }
    public bool AllowOverseas { get; set; }
    public int? ProjectId { get; set; }
    public string? NaturalLanguageInput { get; set; }
    public string? ParserResultJson { get; set; }
    public IReadOnlyList<int> FileIds { get; set; } = Array.Empty<int>();
    public IReadOnlyList<VendorDiscoverySpecificationDto> Specifications { get; set; } = Array.Empty<VendorDiscoverySpecificationDto>();
}

public sealed record VendorDiscoverySettings(
    bool Enabled, decimal SpecificationWeight, decimal ExistingVendorWeight,
    decimal SourceReliabilityWeight, decimal QualificationWeight,
    decimal ServiceAreaWeight, decimal BrandAuthorizationWeight,
    decimal RecommendedScoreThreshold, decimal SpecificationScoreThreshold,
    decimal PartialScoreThreshold)
{
    public decimal WeightTotal => SpecificationWeight + ExistingVendorWeight + SourceReliabilityWeight
        + QualificationWeight + ServiceAreaWeight + BrandAuthorizationWeight;
}

public sealed class VendorDiscoveryFilterDto
{
    public string? SearchNo { get; set; }
    public string? RequirementName { get; set; }
    public int? ProjectId { get; set; }
    public string? CreatedById { get; set; }
    public string? Status { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public bool? IsProjectLevel { get; set; }
}
