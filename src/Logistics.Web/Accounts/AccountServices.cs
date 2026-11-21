using Logistics.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace Logistics.Web.Accounts;

public static class AccountServices
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Conturile: ASP.NET Core Identity pe tabela users, sesiunea în cookie, blocarea unui
        /// cont după prea multe parole greșite și limita de încercări (<see cref="LoginLimiter"/>). Fără
        /// cont se vede doar login-ul: tot restul cere autentificare, în afară de ce e marcat
        /// <c>AllowAnonymous</c>. Cu <see cref="SsoOptions"/> în configurare, se intră prin contul
        /// firmei (OpenID Connect, <see cref="SsoSignIn"/>).
        /// </summary>
        /// <param name="configuration">Setările SSO (<see cref="SsoOptions.Load"/>).</param>
        /// <param name="environment">În Development, furnizorul poate fi și pe http (Keycloak local).</param>
        /// <param name="command">O comandă din terminal: fără SSO (nu intră nimeni în cont din consolă).</param>
        /// <exception cref="InvalidOperationException">Setările SSO, începute dar incomplete sau greșite.</exception>
        public IServiceCollection AddAccounts(IConfiguration configuration, IHostEnvironment environment, bool command = false)
        {
            var sso = command ? SsoOptions.Disabled : SsoOptions.Load(configuration, environment);
            services.AddSingleton(sso);
            services.AddHttpContextAccessor();
            services.AddIdentityCore<User>(options =>
                {
                    // contează lungimea, nu combinațiile de caractere (NIST SP 800-63B)
                    options.Password.RequiredLength = CreateUserCommand.MinimumPasswordLength;
                    options.Password.RequireDigit = false;
                    options.Password.RequireLowercase = false;
                    options.Password.RequireUppercase = false;
                    options.Password.RequireNonAlphanumeric = false;
                    options.Password.RequiredUniqueChars = 1;
                    // numele de cont e emailul: îl verifică Identity ca email, nu ca listă de caractere
                    options.User.AllowedUserNameCharacters = "";
                    options.User.RequireUniqueEmail = true;
                    options.Lockout.MaxFailedAccessAttempts = 5;
                    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                    options.Lockout.AllowedForNewUsers = true;
                })
                .AddUserStore<DbUserStore>()
                .AddSignInManager()
                .AddClaimsPrincipalFactory<UserClaims>()
                .AddErrorDescriber<RomanianIdentityErrors>();

            var authentication = services.AddAuthentication(IdentityConstants.ApplicationScheme)
                .AddCookie(IdentityConstants.ApplicationScheme, SessionCookie.Configure);
            if (sso.IsEnabled)
            {
                // ce a spus furnizorul, cât ajunge omul înapoi la /login/sso/done (SsoSignIn)
                authentication.AddCookie(IdentityConstants.ExternalScheme, options =>
                {
                    options.Cookie.Name = "Logistics.External";
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                    options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
                });
                authentication.AddOpenIdConnect(SsoOptions.Scheme, SsoSignIn.ProviderDisplayName, options => sso.Configure(options, environment));
            }
            services.AddAuthorization(options =>
                options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

            services.AddSingleton<LoginLimiter>();

            services.AddScoped<CurrentUser>();
            services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<CurrentUser>());
            services.AddScoped<CreateUserCommand>();
            services.AddScoped<UnlinkUserCommand>();
            services.AddScoped<SsoSignIn>();

            return services;
        }
    }
}
