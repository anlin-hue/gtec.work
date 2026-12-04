namespace GTec.Procurix.Web.Authorization
{
    public sealed class ProjectResourceResolution
    {
        public bool IsResolved { get; init; }
        public bool ResourceExists { get; init; }
        public int? ProjectId { get; init; }
        public string? ErrorMessage { get; init; }

        public static ProjectResourceResolution Resolved(int projectId) => new()
        {
            IsResolved = true,
            ResourceExists = true,
            ProjectId = projectId
        };

        public static ProjectResourceResolution NotFound() => new()
        {
            IsResolved = true,
            ResourceExists = false
        };

        public static ProjectResourceResolution Invalid(string message) => new()
        {
            IsResolved = false,
            ResourceExists = false,
            ErrorMessage = message
        };
    }
}
