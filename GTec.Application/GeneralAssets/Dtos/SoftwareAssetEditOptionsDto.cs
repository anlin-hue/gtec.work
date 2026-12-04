namespace GTec.Application.GeneralAssets.Dtos
{
    public class SoftwareAssetEditOptionsDto
    {
        public IReadOnlyList<AssetLookupOptionDto> Companies { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> Projects { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> Vendors { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> Devices { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> Employees { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> Locations { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> LicenseTypes { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> LicenseStatuses { get; init; } = Array.Empty<AssetLookupOptionDto>();
    }
}
