namespace GTec.Application.GeneralAssets
{
    public static class AssetDisposalStatusCodes
    {
        public const string Requested = "REQUESTED";
        public const string Completed = "COMPLETED";
        public const string Cancelled = "CANCELLED";
    }

    public static class AssetDisposalText
    {
        public static string StatusName(string? statusCode)
            => statusCode?.Trim().ToUpperInvariant() switch
            {
                AssetDisposalStatusCodes.Requested => "待處理",
                AssetDisposalStatusCodes.Completed => "已報廢",
                AssetDisposalStatusCodes.Cancelled => "已取消",
                _ => statusCode ?? string.Empty
            };
    }
}
