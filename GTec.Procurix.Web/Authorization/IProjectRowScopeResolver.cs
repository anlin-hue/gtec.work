namespace GTec.Procurix.Web.Authorization
{
    public interface IProjectRowScopeResolver
    {
        Task<ProjectRowScopeResolution> ResolveAsync(
            IDictionary<string, object?> actionArguments,
            ProjectResourceType resourceType,
            string argumentName,
            string? propertyName = null,
            CancellationToken cancellationToken = default);
    }
}
