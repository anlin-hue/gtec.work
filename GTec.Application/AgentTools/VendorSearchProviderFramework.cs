namespace GTec.Application.AgentTools;

/// <summary>
/// Persisted/searchable definition for a Vendor Discovery source.
/// JSON field names intentionally match the 598 Search Source Management payload.
/// </summary>
public sealed class VendorSearchSourceDefinition
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CountryCode { get; set; } = "TW";
    public string SourceType { get; set; } = "Association";
    public string Industries { get; set; } = string.Empty;
    public string? SearchUrl { get; set; }
    public string? Adapter { get; set; }
    public bool Enabled { get; set; } = true;
    public int Priority { get; set; }
    public bool PublicAccess { get; set; } = true;
    public bool SupportsKeywordSearch { get; set; } = true;
    public bool SupportsCompanyLookup { get; set; } = true;
    public bool SupportsProductSearch { get; set; } = true;
    public bool SupportsCategorySearch { get; set; } = true;
    public string? Remark { get; set; }
}

public static class VendorSearchSourceDefaults
{
    public const string SettingGroup = "VendorSearchSource";

    public static IReadOnlyList<VendorSearchSourceDefinition> Create() => new List<VendorSearchSourceDefinition>
    {
        New("WEB", "Web Search", "GLOBAL", "WebSearch", "全產業", null, "WebSearchProvider", 10, true, true, true, true, true, "目前 Vendor Discovery 主要探索來源。"),
        New("GCIS", "經濟部 GCIS", "TW", "Government", "全產業", "https://findbiz.nat.gov.tw", "GcisProvider", 20, true, true, true, false, true, "公司登記查詢與企業資料驗證；598 先納入來源管理，執行串接於後續 Multi-Provider Framework。"),
        New("TEEMA", "TEEMA 電電公會", "TW", "Association", "電機、電子、ICT、零組件", "https://b2b.teema.org.tw/", "TeemaProvider", 30, true, true, true, true, true, "公開會員資料搜尋系統；603 起透過來源限定搜尋接入 Multi-Provider Framework。"),
        New("TMBA", "TMBA 工具機公會", "TW", "Association", "CNC、工具機、加工、自動化、零件", "https://www.tmba.org.tw/zh-TW/member-search", "TmbaProvider", 40, true, true, true, true, true, "公開會員資料查詢；603 起接入 Multi-Provider Framework。"),
        New("TPCA", "TPCA 台灣電路板協會", "TW", "Association", "PCB、PCBA、電子構裝、材料、設備", "https://www.tpca.org.tw/web/company_search_list.php", "TpcaProvider", 50, true, true, true, true, true, "公開會員查詢；603 起接入 Multi-Provider Framework。"),
        New("METAL", "金屬品冶製公會", "TW", "Association", "金屬加工、壓鑄、鋁、銅、五金等", "https://www.trmsa.org.tw/front/member?request_locale=zh_TW", "MetalAssociationProvider", 60, true, true, true, true, true, "公開會員廠商與產品分類查詢；604 起接入 Multi-Provider Framework。"),
        New("TEEIA", "TEEIA 電子製造設備公會", "TW", "Association", "半導體、電子設備、自動化", "https://teeia.org.tw/public/index.php/tw/about/member", "TeeiaProvider", 70, true, true, true, true, true, "公開會員列表；604 起接入 Multi-Provider Framework。"),
        New("TAMI", "TAMI 機械公會", "TW", "Association", "機械、設備、零組件", "https://www.tami.org.tw/", "TamiProvider", 80, true, true, true, true, true, "公開會員與產業資料；604 起接入 Multi-Provider Framework。"),
        New("LIGHTING", "照明公會", "TW", "Association", "照明、LED、燈具", "https://lighting.org.tw/Tw/Search/", "LightingAssociationProvider", 90, true, true, true, true, true, "公開產品與會員名錄查詢；604 起接入 Multi-Provider Framework。")
    };

    private static VendorSearchSourceDefinition New(string code, string name, string country, string type, string industries, string? url, string adapter, int priority,
        bool publicAccess, bool keyword, bool company, bool product, bool category, string? remark) => new()
    {
        Code = code,
        Name = name,
        CountryCode = country,
        SourceType = type,
        Industries = industries,
        SearchUrl = url,
        Adapter = adapter,
        Enabled = true,
        Priority = priority,
        PublicAccess = publicAccess,
        SupportsKeywordSearch = keyword,
        SupportsCompanyLookup = company,
        SupportsProductSearch = product,
        SupportsCategorySearch = category,
        Remark = remark
    };
}

public enum SupplierSearchCapability
{
    KeywordSearch,
    CompanyLookup,
    ProductSearch,
    CategorySearch
}

public sealed class SupplierSearchRequest
{
    public int? SearchId { get; init; }
    public int? ExecutionId { get; init; }
    public string RequirementName { get; init; } = string.Empty;
    public string? RequirementDescription { get; init; }
    public string? Industry { get; init; }
    public string? ProductCategory { get; init; }
    public string? ServiceArea { get; init; }
    public bool AllowOverseas { get; init; }
    public IReadOnlyCollection<string> CountryCodes { get; init; } = Array.Empty<string>();
    public IReadOnlyCollection<string> SourceCodes { get; init; } = Array.Empty<string>();
    public IReadOnlyCollection<SupplierSearchCapability> RequiredCapabilities { get; init; } = new[] { SupplierSearchCapability.KeywordSearch };
    /// <summary>Optional company seeds supplied by an earlier provider (for example Web Search -> GCIS verification).</summary>
    public IReadOnlyCollection<SupplierSearchCandidateSeed> SeedCompanies { get; init; } = Array.Empty<SupplierSearchCandidateSeed>();
    /// <summary>Provider-ready query/prompt. Web Search uses the existing Vendor Discovery prompt so 600 preserves search behavior.</summary>
    public string? ProviderQuery { get; init; }
}

public sealed class SupplierSearchPlan
{
    public DateTime PlannedAtUtc { get; init; } = DateTime.UtcNow;
    public IReadOnlyList<SupplierSearchPlanItem> Items { get; init; } = Array.Empty<SupplierSearchPlanItem>();
}

public sealed class SupplierSearchPlanItem
{
    public required VendorSearchSourceDefinition Source { get; init; }
    public bool AdapterAvailable { get; init; }
    public string SelectionReason { get; init; } = string.Empty;
}

public sealed class SupplierSearchCandidateSeed
{
    public string? CompanyName { get; init; }
    public string? TaxId { get; init; }
    public string? Website { get; init; }
    public string? CountryCode { get; init; }
    public string? Summary { get; init; }
    public string? SourceUrl { get; init; }
    public string? EvidenceText { get; init; }
    public decimal? Confidence { get; init; }
    public string? ReferenceId { get; init; }
    public string? RegistrationStatus { get; init; }
    public string? RawResponse { get; init; }
}

public sealed class SupplierSearchProviderResult
{
    public string SourceCode { get; init; } = string.Empty;
    public string SourceName { get; init; } = string.Empty;
    public string Adapter { get; init; } = string.Empty;
    public string Status { get; init; } = "Pending"; // Completed / Skipped / Failed
    public string? Message { get; init; }
    public string? AiProvider { get; init; }
    public string? AiModel { get; init; }
    public int? HttpStatusCode { get; init; }
    public string? ResponseContentType { get; init; }
    public string? RawResponse { get; init; }
    public DateTime StartedAtUtc { get; init; }
    public DateTime CompletedAtUtc { get; init; }
    public TimeSpan Duration => CompletedAtUtc - StartedAtUtc;
    public IReadOnlyList<SupplierSearchCandidateSeed> Candidates { get; init; } = Array.Empty<SupplierSearchCandidateSeed>();
}

public sealed class SupplierSearchPipelineResult
{
    public required SupplierSearchPlan Plan { get; init; }
    public IReadOnlyList<SupplierSearchProviderResult> ProviderResults { get; init; } = Array.Empty<SupplierSearchProviderResult>();
    public int RawCandidateCount => ProviderResults.Sum(x => x.Candidates.Count);
}

public interface IVendorSearchSourceCatalog
{
    Task<IReadOnlyList<VendorSearchSourceDefinition>> GetEnabledAsync(CancellationToken cancellationToken = default);
}

public interface ISupplierSearchProvider
{
    string AdapterCode { get; }
    bool CanHandle(VendorSearchSourceDefinition source);
    Task<SupplierSearchProviderResult> SearchAsync(VendorSearchSourceDefinition source, SupplierSearchRequest request, CancellationToken cancellationToken = default);
}

public interface ISupplierSearchProviderRouter
{
    ISupplierSearchProvider? Resolve(VendorSearchSourceDefinition source);
    bool IsAvailable(VendorSearchSourceDefinition source);
}

public interface ISupplierSearchPlanner
{
    Task<SupplierSearchPlan> CreatePlanAsync(SupplierSearchRequest request, CancellationToken cancellationToken = default);
}

public interface ISupplierSearchPipeline
{
    Task<SupplierSearchPlan> PlanAsync(SupplierSearchRequest request, CancellationToken cancellationToken = default);
    Task<SupplierSearchPipelineResult> ExecuteAsync(SupplierSearchRequest request, CancellationToken cancellationToken = default);
}
