namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetEditOptionsDto
    {
        public IReadOnlyList<AssetLookupOptionDto> Companies { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> Projects { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> Departments { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> Employees { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> Vendors { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> CategoryGroups { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> Categories { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> Statuses { get; init; } = Array.Empty<AssetLookupOptionDto>();
        public IReadOnlyList<AssetLookupOptionDto> Locations { get; init; } = Array.Empty<AssetLookupOptionDto>();
    }
}
