namespace GTec.Application.AgentTools;

public interface ICompanyRegistryLookupService
{
    Task<CompanyRegistryLookupResult> LookupAsync(
        string? businessNo,
        string? companyName,
        CancellationToken cancellationToken = default);
}

public sealed record CompanyRegistryLookupResult
{
    public string ProviderStatus { get; init; } = "Error";
    public string SourceType { get; init; } = "GovernmentOpenData";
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
    public string RawResponse { get; init; } = string.Empty;
    public string? ErrorMessage { get; init; }
}
