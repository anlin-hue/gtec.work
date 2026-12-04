using System.Security.Claims;

namespace GTec.Application.Documents
{
    /// <summary>
    /// 公司文件維護範圍。功能權限仍由 Authorization Policy 控制；
    /// 本類別只負責限制具備異動權限的人員可操作的文件類型與分類。
    /// </summary>
    public sealed class InternalDocumentManagementScope
    {
        public const string SystemAdministratorRole = "SYSTEM_ADMINISTRATOR";
        public const string AdministratorRole = "Admin";
        public const string HumanResourcesEditorRole = "INTERNAL_DOCUMENT_EDITOR";
        public const string FinanceEditorRole = "FINANCE";

        public const string HumanResourcesFormCategoryCode = "HR_FORM";
        public const string FinanceFormCategoryCode = "FINANCE_FORM";

        private InternalDocumentManagementScope(
            bool isUnrestricted,
            bool canManageHumanResources,
            bool canManageFinance)
        {
            IsUnrestricted = isUnrestricted;
            CanManageHumanResources = canManageHumanResources;
            CanManageFinance = canManageFinance;
        }

        public bool IsUnrestricted { get; }
        public bool CanManageHumanResources { get; }
        public bool CanManageFinance { get; }
        public bool HasAnyManagementScope
            => IsUnrestricted || CanManageHumanResources || CanManageFinance;

        public IReadOnlyList<string> AllowedDocumentTypes
        {
            get
            {
                if (IsUnrestricted)
                {
                    return InternalDocumentConstants.DocumentTypes;
                }

                var result = new List<string>();
                if (CanManageHumanResources)
                {
                    result.Add(InternalDocumentConstants.Regulation);
                }

                if (CanManageFinance)
                {
                    result.Add(InternalDocumentConstants.FinancePolicy);
                }

                if (CanManageHumanResources || CanManageFinance)
                {
                    result.Add(InternalDocumentConstants.Form);
                }

                return result;
            }
        }

        public static InternalDocumentManagementScope FromPrincipal(ClaimsPrincipal principal)
        {
            var isUnrestricted = principal.IsInRole(SystemAdministratorRole)
                || principal.IsInRole(AdministratorRole);

            return new InternalDocumentManagementScope(
                isUnrestricted,
                isUnrestricted || principal.IsInRole(HumanResourcesEditorRole),
                isUnrestricted || principal.IsInRole(FinanceEditorRole));
        }

        public bool CanManageRoot(string? documentType)
        {
            if (IsUnrestricted)
            {
                return InternalDocumentConstants.DocumentTypes.Contains(
                    documentType ?? string.Empty,
                    StringComparer.OrdinalIgnoreCase);
            }

            return documentType?.Trim().ToUpperInvariant() switch
            {
                InternalDocumentConstants.Regulation => CanManageHumanResources,
                InternalDocumentConstants.FinancePolicy => CanManageFinance,
                InternalDocumentConstants.Form => CanManageHumanResources || CanManageFinance,
                _ => false
            };
        }

        public bool CanManage(string? documentType, string? categoryCode)
        {
            if (IsUnrestricted)
            {
                return InternalDocumentConstants.DocumentTypes.Contains(
                    documentType ?? string.Empty,
                    StringComparer.OrdinalIgnoreCase);
            }

            var normalizedType = documentType?.Trim().ToUpperInvariant();
            var normalizedCategory = categoryCode?.Trim().ToUpperInvariant();

            return normalizedType switch
            {
                InternalDocumentConstants.Regulation => CanManageHumanResources,
                InternalDocumentConstants.FinancePolicy => CanManageFinance,
                InternalDocumentConstants.Form =>
                    (CanManageHumanResources
                        && normalizedCategory == HumanResourcesFormCategoryCode)
                    || (CanManageFinance
                        && normalizedCategory == FinanceFormCategoryCode),
                _ => false
            };
        }
    }
}
