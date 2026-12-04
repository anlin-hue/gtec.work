using GTec.Application.AgentTools;
using GTec.Domain.Entities;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GTec.Procurix.Web.Areas.AgentTools.Models;

public sealed class VendorDiscoveryIndexViewModel
{
    public IReadOnlyList<VendorDiscoverySearch> Items { get; set; } = Array.Empty<VendorDiscoverySearch>();
    public VendorDiscoveryFilterDto Filter { get; set; } = new();
    public IReadOnlyList<SelectListItem> Projects { get; set; } = Array.Empty<SelectListItem>();
    public bool Enabled { get; set; }
    public bool CanManageAll { get; set; }
    public bool ExcludeFailed { get; set; } = true;
    public IReadOnlyDictionary<int, string> ProjectDisplays { get; set; } = new Dictionary<int, string>();
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalCount { get; set; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}

public sealed class VendorDiscoveryEditViewModel
{
    public VendorDiscoveryEditDto Input { get; set; } = new();
    public IReadOnlyList<SelectListItem> CostCategories { get; set; } = Array.Empty<SelectListItem>();
    public IReadOnlyList<SelectListItem> Projects { get; set; } = Array.Empty<SelectListItem>();
    public IReadOnlyList<VendorDiscoveryFile> Files { get; set; } = Array.Empty<VendorDiscoveryFile>();
    public IReadOnlyDictionary<long, long> FileSizes { get; set; } = new Dictionary<long, long>();
    public IReadOnlyList<VendorDiscoverySearch> SimilarSearches { get; set; } = Array.Empty<VendorDiscoverySearch>();
    public bool Enabled { get; set; }
    public string Status { get; set; } = "Draft";
    public bool HasExecutions { get; set; }
}

public sealed class VendorDiscoveryDetailsViewModel
{
    public VendorDiscoverySearch Search { get; set; } = null!;
    public IReadOnlyList<VendorDiscoveryCandidate> AllCandidates { get; set; } = Array.Empty<VendorDiscoveryCandidate>();
    public string? ProjectDisplay { get; set; }
    public bool CanManageAll { get; set; }
    public IReadOnlyDictionary<int, string> ExistingVendorCodes { get; set; } = new Dictionary<int, string>();
}

public sealed class VendorDiscoveryCandidateDrawerViewModel
{
    public VendorDiscoveryCandidate Candidate { get; set; } = null!;
    public VendorDiscoverySettings? WeightSnapshot { get; set; }
    public int SearchId { get; set; }
    public string? ExistingVendorCode { get; set; }
}

public sealed class VendorDiscoveryCandidateDetailsViewModel
{
    public VendorDiscoveryCandidate Candidate { get; set; } = null!;
    public VendorDiscoverySearch Search { get; set; } = null!;
    public VendorDiscoveryExecution Execution { get; set; } = null!;
    public VendorDiscoverySettings? WeightSnapshot { get; set; }
    public Vendor? LinkedVendor { get; set; }
    public VendorDiscoveryCandidateRegistrySnapshot? LatestRegistrySnapshot { get; set; }
    public IReadOnlyList<VendorDiscoveryCandidateRegistrySnapshot> RegistrySnapshots { get; set; } = Array.Empty<VendorDiscoveryCandidateRegistrySnapshot>();
    public IReadOnlyList<RegistryFieldComparisonViewModel> RegistryComparisons { get; set; } = Array.Empty<RegistryFieldComparisonViewModel>();
    public int CandidateIndex { get; set; }
    public int CandidateCount { get; set; }
    public int? PreviousCandidateId { get; set; }
    public int? NextCandidateId { get; set; }
}

public sealed record RegistryFieldComparisonViewModel(string Label, string? ExploredValue, string? RegisteredValue, string Status);

public sealed class VendorDiscoveryCandidateRowsViewModel
{
    public int SearchId { get; set; }
    public IReadOnlyList<VendorDiscoveryCandidate> Candidates { get; set; } = Array.Empty<VendorDiscoveryCandidate>();
    public string EmptyText { get; set; } = "目前沒有候選供應商。";
    public IReadOnlyDictionary<int, string> ExistingVendorCodes { get; set; } = new Dictionary<int, string>();
}
