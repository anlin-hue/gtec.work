namespace GTec.Domain.Entities;

public sealed class VendorDiscoverySearch
{
    public int Id { get; set; }
    public int? CurrentExecutionId { get; set; }
    public int? CreatedByTutorialSessionId { get; set; }
    public string SearchNo { get; set; } = string.Empty;
    public int? ParentSearchId { get; set; }
    public int? ProjectId { get; set; }
    public string RequirementName { get; set; } = string.Empty;
    public string? CostCategory { get; set; }
    public string? RequirementDescription { get; set; }
    public decimal? Quantity { get; set; }
    public string? ServiceArea { get; set; }
    public string? PreferredBrands { get; set; }
    public string? ExclusionConditions { get; set; }
    public int CandidateCount { get; set; } = 10;
    public bool AllowOverseas { get; set; }
    public string Status { get; set; } = "Draft";
    public string CurrentStage { get; set; } = "Prepare";
    public int ProgressPercent { get; set; }
    public bool CancelRequested { get; set; }
    public bool HasPartialErrors { get; set; }
    public string? FailureMessage { get; set; }
    public string? NaturalLanguageInput { get; set; }
    public string? ParserResultJson { get; set; }
    public string? ConfirmedSpecificationJson { get; set; }
    public bool IsParserResultManuallyModified { get; set; }
    public string SettingsSnapshotJson { get; set; } = "{}";
    public string DeepSeekModel { get; set; } = "deepseek-chat";
    public string PromptVersion { get; set; } = "AGV-P001";
    public string SystemPromptVersion { get; set; } = "AGV-S001";
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public decimal TotalApiCost { get; set; }
    public string CreatedById { get; set; } = string.Empty;
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? LastHeartbeatAt { get; set; }
    public ICollection<VendorDiscoverySpecification> Specifications { get; set; } = new List<VendorDiscoverySpecification>();
    public ICollection<VendorDiscoveryCandidate> Candidates { get; set; } = new List<VendorDiscoveryCandidate>();
    public ICollection<VendorDiscoveryFile> Files { get; set; } = new List<VendorDiscoveryFile>();
    public ICollection<VendorDiscoveryExecution> Executions { get; set; } = new List<VendorDiscoveryExecution>();
    public VendorDiscoveryExecution? CurrentExecution { get; set; }
}

public sealed class VendorDiscoveryExecution
{
    public int Id { get; set; }
    public int SearchId { get; set; }
    public int SequenceNo { get; set; }
    public string Status { get; set; } = "Analyzing";
    public string CurrentStage { get; set; } = "Prepare";
    public int ProgressPercent { get; set; }
    public bool CancelRequested { get; set; }
    public bool HasPartialErrors { get; set; }
    public string? FailureMessage { get; set; }
    public string SearchSnapshotJson { get; set; } = "{}";
    public string SettingsSnapshotJson { get; set; } = "{}";
    public string DeepSeekModel { get; set; } = "deepseek-chat";
    public string Provider { get; set; } = "DeepSeek";
    public int? HttpStatusCode { get; set; }
    public string? ResponseContentType { get; set; }
    public string? RawResponse { get; set; }
    public string ParserStatus { get; set; } = "Pending";
    public string? ParserError { get; set; }
    public DateTime? ResponseReceivedAt { get; set; }
    public string PromptVersion { get; set; } = "AGV-P001";
    public string SystemPromptVersion { get; set; } = "AGV-S001";
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public decimal TotalApiCost { get; set; }
    public string CreatedById { get; set; } = string.Empty;
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? LastHeartbeatAt { get; set; }
    public VendorDiscoverySearch Search { get; set; } = null!;
    public ICollection<VendorDiscoverySpecification> Specifications { get; set; } = new List<VendorDiscoverySpecification>();
    public ICollection<VendorDiscoveryCandidate> Candidates { get; set; } = new List<VendorDiscoveryCandidate>();
    public ICollection<VendorDiscoveryProviderExecution> ProviderExecutions { get; set; } = new List<VendorDiscoveryProviderExecution>();
}

public sealed class VendorDiscoveryProviderExecution
{
    public int Id { get; set; }
    public int ExecutionId { get; set; }
    public string SourceCode { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public string Adapter { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Message { get; set; }
    public string? AiProvider { get; set; }
    public string? AiModel { get; set; }
    public int? HttpStatusCode { get; set; }
    public int CandidateCount { get; set; }
    public long DurationMs { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime CompletedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public VendorDiscoveryExecution Execution { get; set; } = null!;
}


public sealed class VendorDiscoverySpecification
{
    public int Id { get; set; }
    public int SearchId { get; set; }
    public int? ExecutionId { get; set; }
    public int SortOrder { get; set; }
    public string Specification { get; set; } = string.Empty;
    public string Type { get; set; } = "Normal";
    public bool IsAgentClassified { get; set; }
    public bool IsManuallyModified { get; set; }
    public VendorDiscoverySearch Search { get; set; } = null!;
    public VendorDiscoveryExecution? Execution { get; set; }
}

public sealed class VendorDiscoveryCandidate
{
    public int Id { get; set; }
    public int SearchId { get; set; }
    public int? ExecutionId { get; set; }
    public int? VendorId { get; set; }
    public string SourceType { get; set; } = "External";
    public bool IsOverseas { get; set; }
    public string AgentOriginalName { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    public string? FullName { get; set; }
    public string? TaxId { get; set; }
    public string? Website { get; set; }
    public string? WebsiteDomain { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? MainProductsServices { get; set; }
    public string? RegistrationStatus { get; set; }
    public string? RegistrationSourceType { get; set; }
    public string? RegistrationSourceUrl { get; set; }
    public DateTime? IdentityVerifiedAt { get; set; }
    public bool IsIdentityVerified { get; set; }
    public bool HasRecentTransaction { get; set; }
    public bool HasInquiryOrAward { get; set; }
    public string? QualificationStatus { get; set; }
    public string? AgentReason { get; set; }
    public string ResultSection { get; set; } = "PendingVerification";
    public string DecisionStatus { get; set; } = "Undecided";
    public string? DecisionNote { get; set; }
    public int? ConvertedVendorId { get; set; }
    public string? ConvertedVendorCode { get; set; }
    public DateTime? ConvertedAt { get; set; }
    public int Rank { get; set; }
    public DateTime CreatedAt { get; set; }
    public VendorDiscoverySearch Search { get; set; } = null!;
    public VendorDiscoveryExecution? Execution { get; set; }
    public VendorDiscoveryCandidateScore? Score { get; set; }
    public ICollection<VendorDiscoverySpecificationMatch> SpecificationMatches { get; set; } = new List<VendorDiscoverySpecificationMatch>();
    public ICollection<VendorDiscoveryEvidence> Evidence { get; set; } = new List<VendorDiscoveryEvidence>();
    public ICollection<VendorDiscoveryDecisionAudit> DecisionAudits { get; set; } = new List<VendorDiscoveryDecisionAudit>();
    public ICollection<VendorDiscoveryCandidateRegistrySnapshot> RegistrySnapshots { get; set; } = new List<VendorDiscoveryCandidateRegistrySnapshot>();
    public ICollection<VendorDiscoveryCandidateSource> Sources { get; set; } = new List<VendorDiscoveryCandidateSource>();
}

public sealed class VendorDiscoveryCandidateSource
{
    public int Id { get; set; }
    public int CandidateId { get; set; }
    public int ExecutionId { get; set; }
    public string SourceCode { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public string? SourceUrl { get; set; }
    public string? EvidenceText { get; set; }
    public string? ExternalReference { get; set; }
    public bool IsPrimary { get; set; }
    public DateTime RetrievedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public VendorDiscoveryCandidate Candidate { get; set; } = null!;
    public VendorDiscoveryExecution Execution { get; set; } = null!;
}


public sealed class VendorDiscoveryCandidateRegistrySnapshot
{
    public int Id { get; set; }
    public int CandidateId { get; set; }
    public int ExecutionId { get; set; }
    public string SourceType { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public string? SourceUrl { get; set; }
    public string? BusinessNo { get; set; }
    public string? RegisteredName { get; set; }
    public string? CompanyStatus { get; set; }
    public string? CompanyType { get; set; }
    public string? ResponsiblePerson { get; set; }
    public string? RegisteredAddress { get; set; }
    public decimal? CapitalAmount { get; set; }
    public decimal? PaidInCapitalAmount { get; set; }
    public DateTime? EstablishmentDate { get; set; }
    public DateTime? LastApprovedDate { get; set; }
    public string VerificationStatus { get; set; } = "Pending";
    public decimal? MatchScore { get; set; }
    public string? MatchReason { get; set; }
    public DateTime RetrievedAt { get; set; }
    public string RawResponse { get; set; } = string.Empty;
    public bool IsHumanConfirmed { get; set; }
    public string? ConfirmedById { get; set; }
    public string? ConfirmedByName { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public VendorDiscoveryCandidate Candidate { get; set; } = null!;
    public VendorDiscoveryExecution Execution { get; set; } = null!;
}

public sealed class VendorDiscoveryCandidateScore
{
    public int CandidateId { get; set; }
    public decimal SpecificationScore { get; set; }
    public decimal ExistingVendorScore { get; set; }
    public decimal SourceReliabilityScore { get; set; }
    public decimal QualificationScore { get; set; }
    public decimal ServiceAreaScore { get; set; }
    public decimal BrandAuthorizationScore { get; set; }
    public decimal TotalScore { get; set; }
    public VendorDiscoveryCandidate Candidate { get; set; } = null!;
}

public sealed class VendorDiscoverySpecificationMatch
{
    public int Id { get; set; }
    public int CandidateId { get; set; }
    public int SpecificationId { get; set; }
    public string Status { get; set; } = "Pending";
    public decimal Score { get; set; }
    public string? Reason { get; set; }
    public string? EvidenceSummary { get; set; }
    public VendorDiscoveryCandidate Candidate { get; set; } = null!;
    public VendorDiscoverySpecification Specification { get; set; } = null!;
}

public sealed class VendorDiscoveryEvidence
{
    public int Id { get; set; }
    public int CandidateId { get; set; }
    public int? SpecificationId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? PageTitle { get; set; }
    public string SourceType { get; set; } = string.Empty;
    public string? EvidenceSummary { get; set; }
    public DateTime VerifiedAt { get; set; }
    public DateTime? PublishedAt { get; set; }
    public bool IsPrimary { get; set; }
    public VendorDiscoveryCandidate Candidate { get; set; } = null!;
}

public sealed class VendorDiscoveryDecisionAudit
{
    public int Id { get; set; }
    public int CandidateId { get; set; }
    public string OldStatus { get; set; } = string.Empty;
    public string NewStatus { get; set; } = string.Empty;
    public string ChangedById { get; set; } = string.Empty;
    public string ChangedByName { get; set; } = string.Empty;
    public DateTime ChangedAt { get; set; }
    public string? Note { get; set; }
    public VendorDiscoveryCandidate Candidate { get; set; } = null!;
}

public sealed class VendorDiscoveryFile
{
    public int Id { get; set; }
    public int SearchId { get; set; }
    public int FileMasterId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string? ParserResultJson { get; set; }
    public DateTime CreatedAt { get; set; }
    public VendorDiscoverySearch Search { get; set; } = null!;
}
