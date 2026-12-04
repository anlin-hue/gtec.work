using GTec.Application.Localization;
using GTec.Infrastructure.Services.Localization;
using Microsoft.AspNetCore.Localization;
namespace GTec.Procurix.Web.Localization;

public static class LocalizationRegistration
{
    public static IServiceCollection AddGlobalLocalization(this IServiceCollection services)
    {
        services.AddLocalization(options => options.ResourcesPath = "Resources");
        services.AddScoped<ICurrentCulture, CurrentCulture>();
        services.AddScoped<ILocalizationLookupService, LocalizationLookupService>();
        services.Configure<RequestLocalizationOptions>(options =>
        {
            options.SetDefaultCulture(SupportedLanguages.Default)
                .AddSupportedCultures(SupportedLanguages.All.ToArray())
                .AddSupportedUICultures(SupportedLanguages.All.ToArray());
            options.FallBackToParentCultures = false;
            options.FallBackToParentUICultures = false;
            options.ApplyCurrentCultureToResponseHeaders = true;
            options.RequestCultureProviders.Clear();
            options.RequestCultureProviders.Add(new UserProfileCultureProvider());
            options.RequestCultureProviders.Add(new CookieRequestCultureProvider());
        });
        services.AddOptions<Microsoft.AspNetCore.Mvc.MvcOptions>()
            .Configure<Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>>((options,text) =>
            {
                options.ModelBindingMessageProvider.SetValueMustNotBeNullAccessor(name => text["Validation.Required",name].Value);
                options.ModelBindingMessageProvider.SetValueIsInvalidAccessor(name => text["Validation.InvalidValue",name].Value);
            });
        return services;
    }
}
