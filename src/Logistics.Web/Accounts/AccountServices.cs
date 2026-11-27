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
        /// în Microsoft Entra ID, iar sesiunea se ține într-un cookie (<see cref="SessionCookie"/>), pe
        /// care îl folosește aplicația React de pe adresa ei (<see cref="Frontend"/>: CORS cu cookie-uri,
        /// doar pentru ea). Rutele cer autentificare, cu excepția celor marcate <c>AllowAnonymous</c>.
        /// </summary>
        /// <param name="configuration">Setările furnizorului de identitate (<see cref="SsoOptions.Load"/>) și adresa aplicației (<see cref="Frontend.Load"/>).</param>
        /// <param name="command">O comandă din terminal: fără furnizor și fără aplicație (nu intră nimeni în cont din consolă).</param>
        /// <exception cref="InvalidOperationException">Setările furnizorului sau adresa aplicației lipsesc sau sunt greșite.</exception>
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
            var frontend = Frontend.Load(configuration);
            services.AddSingleton(sso);
            services.AddSingleton(frontend);
            services.AddScoped<SsoSignIn>();
            services.AddCors(cors => cors.AddDefaultPolicy(policy => policy
                .WithOrigins(frontend.Origin)
                .AllowCredentials()
                .WithMethods(HttpMethods.Get, HttpMethods.Post, HttpMethods.Put, HttpMethods.Delete)
                .WithHeaders(Microsoft.Net.Http.Headers.HeaderNames.ContentType)));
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
                .AddOpenIdConnect(SsoOptions.Scheme, UserAccounts.ProviderDisplayName, options => sso.Configure(options, frontend));
            services.AddAuthorization(options =>
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
                options.AddPolicy(Permissions.ChangeSettings, policy => policy.RequireAuthenticatedUser().RequireRole(User.Admin));
            });

            return services;
        }
    }
}
