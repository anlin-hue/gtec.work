namespace GTec.Procurix.Web.Authorization
{
    public sealed class ProjectRowScopeResolution
    {
        public bool IsResolved { get; init; }
        public bool ResourceExists { get; init; }
        public int? ProjectId { get; init; }
        public int? OwnerEmployeeId { get; init; }
        public string? OwnerUserId { get; init; }
        public bool IsNewResource { get; init; }
        public string? ErrorMessage { get; init; }

        public static ProjectRowScopeResolution Resolved(
            int projectId,
            int? ownerEmployeeId = null,
            string? ownerUserId = null,
            bool isNewResource = false) => new()
        {
            IsResolved = true,
            ResourceExists = true,
            ProjectId = projectId,
            OwnerEmployeeId = ownerEmployeeId,
            OwnerUserId = ownerUserId,
            IsNewResource = isNewResource
        };

        public static ProjectRowScopeResolution NotFound() => new()
        {
            IsResolved = true,
            ResourceExists = false
        };

        public static ProjectRowScopeResolution Invalid(string message) => new()
        {
            IsResolved = false,
            ErrorMessage = message
        };
    }
}
