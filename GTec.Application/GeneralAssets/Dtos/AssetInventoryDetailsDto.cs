namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetInventoryDetailsDto
    {
        public AssetInventoryDto Inventory { get; init; } = new();
        public IReadOnlyList<AssetInventoryItemListItemDto> Items { get; init; } = Array.Empty<AssetInventoryItemListItemDto>();
    }
}
