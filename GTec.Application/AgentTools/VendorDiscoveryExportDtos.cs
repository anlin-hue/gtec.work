namespace GTec.Application.AgentTools;

public sealed class VendorComparisonExportDto
{
    public int SearchId { get; init; }
    public string SearchNo { get; init; } = string.Empty;
    public string RequirementName { get; init; } = string.Empty;
    public string? ProjectDisplay { get; init; }
    public int ExecutionId { get; init; }
    public int ExecutionSequence { get; init; }
    public VendorDiscoverySettings WeightSnapshot { get; init; } = null!;
    public DateTime GeneratedAt { get; init; }
    public IReadOnlyList<VendorComparisonCandidateDto> Candidates { get; init; } = Array.Empty<VendorComparisonCandidateDto>();
    public IReadOnlyList<VendorComparisonSpecificationDto> Specifications { get; init; } = Array.Empty<VendorComparisonSpecificationDto>();
}

public sealed class VendorComparisonCandidateDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? ShortName { get; init; }
    public string? TaxId { get; init; }
    public string? Address { get; init; }
    public string? Phone { get; init; }
    public string? Email { get; init; }
    public string? Website { get; init; }
    public string SourceType { get; init; } = string.Empty;
    public string? RegistrationStatus { get; init; }
    public string? MainProductsServices { get; init; }
    public string? QualificationStatus { get; init; }
    public string? AgentReason { get; init; }
    public string DecisionStatus { get; init; } = string.Empty;
    public string? DecisionNote { get; init; }
    public decimal SpecificationScore { get; init; }
    public decimal ExistingVendorScore { get; init; }
    public decimal SourceReliabilityScore { get; init; }
    public decimal QualificationScore { get; init; }
    public decimal ServiceAreaScore { get; init; }
    public decimal BrandAuthorizationScore { get; init; }
    public decimal TotalScore { get; init; }
    public IReadOnlyList<VendorComparisonMatchDto> SpecificationMatches { get; init; } = Array.Empty<VendorComparisonMatchDto>();
    public IReadOnlyList<VendorComparisonEvidenceDto> Evidence { get; init; } = Array.Empty<VendorComparisonEvidenceDto>();
    public VendorCandidateRegistrySnapshotDto? RegistrySnapshot { get; init; }
}

public sealed class VendorCandidateRegistrySnapshotDto
{
    public string SourceName { get; init; } = string.Empty;
    public string? SourceUrl { get; init; }
    public string? BusinessNo { get; init; }
    public string? RegisteredName { get; init; }
    public string? CompanyStatus { get; init; }
    public string? CompanyType { get; init; }
    public string? ResponsiblePerson { get; init; }
    public string? RegisteredAddress { get; init; }
    public decimal? CapitalAmount { get; init; }
    public decimal? PaidInCapitalAmount { get; init; }
    public DateTime? EstablishmentDate { get; init; }
    public DateTime? LastApprovedDate { get; init; }
    public string VerificationStatus { get; init; } = string.Empty;
    public decimal? MatchScore { get; init; }
    public string? MatchReason { get; init; }
    public DateTime RetrievedAt { get; init; }
}

public sealed class VendorComparisonSpecificationDto
{
    public int Id { get; init; }
    public int SortOrder { get; init; }
    public string Specification { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
}

public sealed class VendorComparisonMatchDto
{
    public int SpecificationId { get; init; }
    public string Specification { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public decimal Score { get; init; }
    public string? Reason { get; init; }
    public string? Evidence { get; init; }
}

public sealed class VendorComparisonEvidenceDto
{
    public string Name { get; init; } = string.Empty;
    public string SourceType { get; init; } = string.Empty;
    public string Url { get; init; } = string.Empty;
    public string? Summary { get; init; }
    public bool IsPrimary { get; init; }
    public DateTime VerifiedAt { get; init; }
}
