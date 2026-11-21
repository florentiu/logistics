using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Tms.Shared;

namespace Tms.Web.Accounts;

public static class AccountServices
{
    /// <summary>Politica de limitare pentru încercările de intrare (<see cref="LoginController"/>).</summary>
    public const string LoginRateLimit = "login";

    /// <summary>Câte încercări de intrare pe minut de la aceeași adresă IP (un depozit întreg poate ieși prin aceeași adresă).</summary>
    public const int LoginAttemptsPerMinute = 30;

    extension(IServiceCollection services)
    {
        /// <summary>
        /// Conturile: ASP.NET Core Identity pe tabela users, sesiunea în cookie, blocarea unui
        /// cont după prea multe parole greșite și limita de încercări de la aceeași adresă. Fără
        /// cont se vede doar login-ul: tot restul cere autentificare, în afară de ce e marcat
        /// <c>AllowAnonymous</c>.
        /// </summary>
        public IServiceCollection AddTmsAccounts()
        {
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

            services.AddAuthentication(IdentityConstants.ApplicationScheme)
                .AddCookie(IdentityConstants.ApplicationScheme, SessionCookie.Configure);
            services.AddAuthorization(options =>
                options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddPolicy(LoginRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = LoginAttemptsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
                options.OnRejected = (context, _) =>
                {
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
                    {
                        context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retry.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                    }

                    return ValueTask.CompletedTask;
                };
            });

            services.AddScoped<CurrentUser>();
            services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<CurrentUser>());
            services.AddScoped<CreateUserCommand>();

            return services;
        }
    }
}
