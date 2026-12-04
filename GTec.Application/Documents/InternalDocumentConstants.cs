namespace GTec.Application.Documents
{
    public static class InternalDocumentConstants
    {
        private const string RootNavigationKeyPrefix = "doc_root_";

        public const string Regulation = "REGULATION";
        public const string FinancePolicy = "FINANCE_POLICY";
        public const string Presentation = "PRESENTATION";
        public const string Form = "FORM";
        public const string General = "GENERAL";
        public const string Sop = "SOP";
        public const string SopSupport = "SOP_SUPPORT";
        public const string SopSupportType = "SOP_SUPPORT_TYPE";

        public static readonly string[] DocumentTypes =
        {
            Regulation,
            FinancePolicy,
            Presentation,
            Form,
            General,
            Sop,
            SopSupport
        };
        public static readonly string[] Statuses = { "Draft", "Published", "Archived" };
        public static readonly string[] AccessScopes = { "INTERNAL", "DEPARTMENT", "RESTRICTED" };

        public static string GetDocumentTypeText(string? value) => value switch
        {
            Regulation => "人事管理規章",
            FinancePolicy => "財務辦法",
            Presentation => "公司簡報",
            Form => "公司表單",
            General => "一般文件",
            Sop => "標準作業程序",
            SopSupport => "SOP 配套文件",
            _ => value ?? string.Empty
        };

        public static string GetRootNavigationKey(int rootCategoryId)
            => $"{RootNavigationKeyPrefix}{rootCategoryId}";

        public static bool TryGetRootCategoryIdFromNavigationKey(string? value, out int rootCategoryId)
        {
            rootCategoryId = 0;
            if (string.IsNullOrWhiteSpace(value)
                || !value.StartsWith(RootNavigationKeyPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return int.TryParse(value[RootNavigationKeyPrefix.Length..], out rootCategoryId)
                && rootCategoryId > 0;
        }

        // 舊網址相容：198 起 Site Sidebar 與 Page Tab 改由資料庫根分類動態產生。
        public static string GetNavigationKey(string? value) => value switch
        {
            Regulation => "doc_regulation",
            FinancePolicy => "doc_finance_policy",
            Presentation => "doc_presentation",
            Form => "doc_form",
            General => "doc_general",
            Sop => "doc_sop",
            SopSupport => "doc_sop_support",
            _ => "doc_regulation"
        };

        public static string GetDocumentTypeFromNavigationKey(string? value) => value switch
        {
            "doc_finance_policy" => FinancePolicy,
            "doc_presentation" => Presentation,
            "doc_form" => Form,
            "doc_general" => General,
            "doc_sop" => Sop,
            "doc_sop_support" => SopSupport,
            _ => Regulation
        };

        public static string GetStatusText(string? value) => value switch
        {
            "Draft" => "草稿",
            "Published" => "已發布",
            "Archived" => "已封存",
            _ => value ?? string.Empty
        };

        public static string GetAccessScopeText(string? value) => value switch
        {
            "INTERNAL" => "全公司",
            "DEPARTMENT" => "負責部門",
            "RESTRICTED" => "指定權限",
            _ => value ?? string.Empty
        };
    }
}
