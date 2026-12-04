using GTec.Application.Common.Models;
using GTec.Application.Masters.Dtos;

namespace GTec.Procurix.Web.Areas.Pwa.Models;

public sealed class PwaVendorLookupFilterViewModel
{
    public string? Keyword { get; set; }
    public int? CategoryCodeId { get; set; }
    public string? ContactKeyword { get; set; }
    public bool? IsActive { get; set; }
}

public sealed class PwaVendorLookupContactViewModel
{
    public string ContactName { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public string? JobTitle { get; set; }
    public string? RoleName { get; set; }
    public string? Phone { get; set; }
    public string? PhoneExtension { get; set; }
    public string? Mobile { get; set; }
    public string? Email { get; set; }
    public bool IsPrimary { get; set; }
}

public sealed class PwaVendorLookupItemViewModel
{
    public int Id { get; set; }
    public string? VendorCode { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    public string? TaxIdNumber { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; }
    public IReadOnlyList<string> CategoryNames { get; set; } = Array.Empty<string>();
    public IReadOnlyList<PwaVendorLookupContactViewModel> Contacts { get; set; } = Array.Empty<PwaVendorLookupContactViewModel>();
}

public sealed class PwaVendorLookupPageViewModel
{
    public PwaVendorLookupFilterViewModel Filter { get; set; } = new();
    public IReadOnlyList<CodeOptionDto> CategoryOptions { get; set; } = Array.Empty<CodeOptionDto>();
    public PagedResult<PwaVendorLookupItemViewModel> Vendors { get; set; } = new();
}
