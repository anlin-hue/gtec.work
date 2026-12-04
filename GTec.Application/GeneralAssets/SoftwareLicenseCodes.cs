namespace GTec.Application.GeneralAssets
{
    public static class SoftwareLicenseTypeCodes
    {
        public const string Perpetual = "PERPETUAL";
        public const string Subscription = "SUBSCRIPTION";
        public const string Volume = "VOLUME";
        public const string Saas = "SAAS";
    }

    public static class SoftwareLicenseStatusCodes
    {
        public const string Available = "AVAILABLE";
        public const string Assigned = "ASSIGNED";
        public const string Expired = "EXPIRED";
        public const string Cancelled = "CANCELLED";
    }

    public static class SoftwareAssetImportBatchStatusCodes
    {
        public const string Staged = "STAGED";
        public const string Validated = "VALIDATED";
        public const string Completed = "COMPLETED";
        public const string Cancelled = "CANCELLED";
    }

    public static class SoftwareAssetImportRowStatusCodes
    {
        public const string Pending = "PENDING";
        public const string Ready = "READY";
        public const string Invalid = "INVALID";
        public const string Imported = "IMPORTED";
        public const string Skipped = "SKIPPED";
    }
}
