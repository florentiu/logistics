using Logistics.Settings;
using Logistics.Shared;
using Logistics.Web.Accounts;
using Logistics.Web.Infrastructure;

namespace Logistics.Web.Modules.Platform;

/// <summary>
/// Platforma: ce are orice firmă, oricare i-ar fi modulele. Căutarea și excepțiile din bara de
/// sus, Setările, logo-ul firmei și adaptoarele comune (setările, HTTP). Nu poate fi oprită.
/// </summary>
public sealed class PlatformModule : Module
{
    /// <summary>Setări, logo: doar administratorul.</summary>
    public const string ChangeSettings = "setari.schimba";

    public override string Id => "platform";

    public override string Title => "Platformă";

    public override bool Optional => false;

    /// <summary>Clientul HTTP al integrărilor (transportatori, ERP): 30 s pentru răspuns, 5 s pentru conectare.</summary>
    public const string IntegrationsClient = "integrations";

    public override void Register(IServiceCollection services)
    {
        services.AddScoped<SettingsStore>();
        services.AddSingleton<SettingsValidator>();
        services.AddSingleton<LogoFiles>();
        services.AddHttpClient(IntegrationsClient, client => client.Timeout = TimeSpan.FromSeconds(30))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(5) });
        services.AddScoped<IUrlGenerator, AppUrls>();
        services.AddTransient<IHttpTransport>(provider =>
            new HttpClientTransport(provider.GetRequiredService<IHttpClientFactory>().CreateClient(IntegrationsClient)));
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Administration, "settings", "Setări", "settings", 10, key: "s"),
    ];

    public override IReadOnlyDictionary<string, Action<Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder>> Permissions =>
        new Dictionary<string, Action<Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder>>
        {
            [ChangeSettings] = policy => policy.RequireAuthenticatedUser().RequireRole(User.Admin),
        };
}
