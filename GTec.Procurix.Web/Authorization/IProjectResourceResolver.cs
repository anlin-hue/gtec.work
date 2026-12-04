namespace GTec.Procurix.Web.Authorization
{
    public interface IProjectResourceResolver
    {
        Task<ProjectResourceResolution> ResolveAsync(
            IDictionary<string, object?> actionArguments,
            ProjectResourceType resourceType,
            string argumentName,
            string? propertyName = null,
            CancellationToken cancellationToken = default);
    }
}
