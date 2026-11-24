using Logistics.Domain.Shared;
using Logistics.Infrastructure.Accounts;
using Microsoft.AspNetCore.Authorization;

namespace Logistics.Web.Accounts;

public static class AccountServices
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Conturile locale sunt salvate prin EF Core. Autentificarea se face prin contul firmei
        /// în Microsoft Entra ID, iar sesiunea se ține într-un cookie (<see cref="SessionCookie"/>).
        /// Rutele cer autentificare, cu excepția celor marcate <c>AllowAnonymous</c>.
        /// </summary>
        /// <param name="configuration">Setările furnizorului de identitate (<see cref="SsoOptions.Load"/>).</param>
        /// <param name="command">O comandă din terminal: fără furnizor (nu intră nimeni în cont din consolă).</param>
        /// <exception cref="InvalidOperationException">Setările furnizorului lipsesc, sunt incomplete sau greșite.</exception>
        public IServiceCollection AddAccounts(IConfiguration configuration, bool command = false)
        {
            services.AddHttpContextAccessor();
            services.AddScoped<CurrentUser>();
            services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<CurrentUser>());
            if (command)
            {
                return services;
            }

            var sso = SsoOptions.Load(configuration);
            services.AddSingleton(sso);
            services.AddScoped<SsoSignIn>();
            services.AddAuthentication(SessionCookie.Scheme)
                .AddCookie(SessionCookie.Scheme, SessionCookie.Configure)
                // Identitatea de la furnizor, cât browserul revine la /login/sso/done.
                .AddCookie(SsoOptions.ExternalScheme, options =>
                {
                    options.Cookie.Name = "Logistics.External";
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                    options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
                })
                .AddOpenIdConnect(SsoOptions.Scheme, UserAccounts.ProviderDisplayName, sso.Configure);
            services.AddAuthorization(options =>
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
                options.AddPolicy(Permissions.ChangeSettings, policy => policy.RequireAuthenticatedUser().RequireRole(User.Admin));
                options.AddPolicy(Permissions.ConfigureWarehouse, policy => policy.RequireAuthenticatedUser().RequireRole(User.Admin, User.WarehouseManager));
            });

            return services;
        }
    }
}
