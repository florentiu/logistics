using Logistics.Host.Accounts;
using Logistics.Host.Infrastructure;
using Logistics.Kernel;
using Logistics.Platform.Modules;
using Logistics.Settings.Domain;

namespace Logistics.Host.Platform;

/// <summary>
/// Platforma: ce are orice firmă, oricare i-ar fi modulele. Căutarea și excepțiile din bara de
/// sus, Setările și adaptoarele comune (setările, HTTP). Nu poate fi oprită.
/// </summary>
public sealed class PlatformModule : Module
{
    public override string Id => "platform";

    public override string Title => "Platformă";

    public override bool Optional => false;

    /// <summary>Clientul HTTP al integrărilor (transportatori, ERP): 30 s pentru răspuns, 5 s pentru conectare.</summary>
    public const string IntegrationsClient = "integrations";

    public override void Register(IServiceCollection services)
    {
        services.AddScoped<SettingsStore>();
        services.AddSingleton<SettingsValidator>();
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
            [PlatformPermissions.ChangeSettings] = policy => policy.RequireAuthenticatedUser().RequireRole(User.Admin),
        };
}
