using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace GTec.Procurix.Web.Authorization
{
    public sealed class PermissionAuthorizationPolicyProvider : DefaultAuthorizationPolicyProvider
    {
        public PermissionAuthorizationPolicyProvider(IOptions<AuthorizationOptions> options)
            : base(options)
        {
        }

        public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
        {
            var policy = await base.GetPolicyAsync(policyName);
            if (policy != null)
            {
                return policy;
            }

            if (!string.IsNullOrWhiteSpace(policyName) && policyName.Contains('.'))
            {
                return new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .AddRequirements(new PermissionRequirement(policyName))
                    .Build();
            }

            return null;
        }
    }
}
