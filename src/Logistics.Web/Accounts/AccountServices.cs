using Logistics.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace Logistics.Web.Accounts;

public static class AccountServices
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Conturile: ASP.NET Core Identity pe tabela users, fără parole. Se intră doar prin contul
        /// firmei (OpenID Connect, <see cref="SsoOptions"/>, <see cref="SsoSignIn"/>), iar sesiunea
        /// e un cookie (<see cref="SessionCookie"/>). Fără cont se vede doar login-ul: tot restul
        /// cere autentificare, în afară de ce e marcat <c>AllowAnonymous</c>.
        /// </summary>
        /// <param name="configuration">Setările furnizorului de identitate (<see cref="SsoOptions.Load"/>).</param>
        /// <param name="environment">În Development, furnizorul poate fi și pe http (Keycloak local).</param>
        /// <param name="command">O comandă din terminal: fără furnizor (nu intră nimeni în cont din consolă).</param>
        /// <exception cref="InvalidOperationException">Setările furnizorului lipsesc, sunt incomplete sau greșite.</exception>
        public IServiceCollection AddAccounts(IConfiguration configuration, IHostEnvironment environment, bool command = false)
        {
            services.AddHttpContextAccessor();
            services.AddScoped<CurrentUser>();
            services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<CurrentUser>());
            if (command)
            {
                return services;
            }

            services.AddIdentityCore<User>(options =>
                {
                    // Identity folosește emailul ca nume de cont pentru validarea formatului și a unicității.
                    options.User.AllowedUserNameCharacters = "";
                    options.User.RequireUniqueEmail = true;
                })
                .AddUserStore<DbUserStore>()
                .AddSignInManager()
                .AddClaimsPrincipalFactory<UserClaims>();
            var sso = SsoOptions.Load(configuration, environment);
            services.AddSingleton(sso);
            services.AddScoped<SsoSignIn>();
            services.AddAuthentication(IdentityConstants.ApplicationScheme)
                .AddCookie(IdentityConstants.ApplicationScheme, SessionCookie.Configure)
                // ce a spus furnizorul, cât ajunge omul înapoi la /login/sso/done (SsoSignIn)
                .AddCookie(IdentityConstants.ExternalScheme, options =>
                {
                    options.Cookie.Name = "Logistics.External";
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                    options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
                })
                .AddOpenIdConnect(SsoOptions.Scheme, SsoSignIn.ProviderDisplayName, options => sso.Configure(options, environment));
            services.AddAuthorization(options =>
                options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

            return services;
        }
    }
}
