using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Tms.Shared;

namespace Tms.Web.Accounts;

public static class AccountServices
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Conturile: ASP.NET Identity pe tabela users, sesiunea în cookie, intrarea limitată și
        /// comanda pentru un cont nou. Fără cont se vede doar login-ul: tot restul cere
        /// autentificare, în afară de ce e marcat <c>AllowAnonymous</c>.
        /// </summary>
        public IServiceCollection AddTmsAccounts()
        {
            services.AddHttpContextAccessor();
            // înaintea lui AddIdentityCore, care le pune pe ale lui doar dacă lipsesc
            services.AddScoped<ILookupNormalizer, LowercaseNormalizer>();
            services.AddScoped<IPasswordHasher<User>, UserPasswordHasher>();

            services.AddIdentityCore<User>(options =>
                {
                    // ca în Laravel: doar lungimea (comanda tms:utilizator)
                    options.Password.RequiredLength = CreateUserCommand.MinimumPasswordLength;
                    options.Password.RequireDigit = false;
                    options.Password.RequireLowercase = false;
                    options.Password.RequireUppercase = false;
                    options.Password.RequireNonAlphanumeric = false;
                    options.Password.RequiredUniqueChars = 1;
                    options.User.AllowedUserNameCharacters = ""; // emailul e verificat de comandă
                })
                .AddUserStore<DbUserStore>()
                .AddSignInManager()
                .AddClaimsPrincipalFactory<UserClaims>();
            services.AddScoped<DbUserStore>();

            services.AddAuthentication(IdentityConstants.ApplicationScheme)
                .AddCookie(IdentityConstants.ApplicationScheme, SessionCookie.Configure);
            services.AddAuthorization(options =>
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
                Permissions.Add(options);
            });

            services.AddSingleton<LoginThrottle>();
            services.AddScoped<CurrentUser>();
            services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<CurrentUser>());
            services.AddScoped<CreateUserCommand>();

            return services;
        }
    }
}
