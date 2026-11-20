using Tms.Settings;
using Tms.Shared;
using Tms.Web.Accounts;
using Tms.Web.Appearance;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules.Platform;

/// <summary>
/// Platforma: ce are orice firmă, oricare i-ar fi modulele. Căutarea și excepțiile din bara de
/// sus, Setările, Aspectul, logo-ul firmei și adaptoarele comune (setările, HTTP). Nu poate fi oprită.
/// </summary>
public sealed class PlatformModule : Module
{
    /// <summary>Setări, Aspect, logo: doar administratorul.</summary>
    public const string ChangeSettings = "setari.schimba";

    public override string Id => "platform";

    public override string Title => "Platformă";

    public override bool Optional => false;

    /// <summary>Clientul HTTP al integrărilor (transportatori, ERP): 30 s pentru răspuns, 5 s pentru conectare (ca în Laravel).</summary>
    public const string IntegrationsClient = "integrations";

    public override void Register(IServiceCollection services)
    {
        services.AddTmsAppearance();
        services.AddScoped<SettingsStore>();
        services.AddSingleton<LogoFiles>();
        services.AddHttpClient(IntegrationsClient, client => client.Timeout = TimeSpan.FromSeconds(30))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(5) });
        services.AddScoped<IUrlGenerator, AppUrls>();
        services.AddTransient<IHttpTransport>(provider =>
            new HttpClientTransport(provider.GetRequiredService<IHttpClientFactory>().CreateClient(IntegrationsClient)));
    }

    public override IReadOnlyList<MenuItem> Menu =>
    [
        new(Area.Administration, "settings", "Setări", """<path d="M4 6h9M17 6h3M4 12h3M11 12h9M4 18h11M19 18h1"/><circle cx="15" cy="6" r="2"/><circle cx="9" cy="12" r="2"/><circle cx="17" cy="18" r="2"/>""", 10, key: "s"),
        new(Area.Administration, "appearance", "Aspect", """<path d="M3 3h8v8H3zM13 3h8v8h-8zM3 13h8v8H3z"/><path d="M13 17h8M17 13v8"/>""", 20),
    ];

    public override IReadOnlyDictionary<string, Action<Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder>> Permissions =>
        new Dictionary<string, Action<Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder>>
        {
            [ChangeSettings] = policy => policy.RequireAuthenticatedUser().RequireRole(User.Admin),
        };
}
