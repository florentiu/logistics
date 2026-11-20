using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.Extensions.WebEncoders;
using Tms.Web.Http.Controllers;
using Tms.Web.Infrastructure;

namespace Tms.Web.Shell;

public static class ShellServices
{
    extension(IServiceCollection services)
    {
        /// <summary>Paginile (Razor): fereastra din jurul lor (<see cref="PageFrames"/>) și interfața (<see cref="Vite"/>).</summary>
        public IServiceCollection AddTmsPages()
        {
            services.AddSingleton(provider => Vite.From(provider.GetRequiredService<IConfiguration>(), provider.GetRequiredService<IHostEnvironment>()));
            services.AddScoped<PageFrames>();
            // diacriticele rămân ca atare în HTML, ca în Blade (Razor le-ar scrie ca &#x103;)
            services.Configure<WebEncoderOptions>(options => options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

            return services;
        }
    }

    extension(WebApplication app)
    {
        /// <summary>
        /// Paginile de eroare și interfața: o excepție arată „Ceva n-a mers” (dacă nu e
        /// <see cref="ErrorPage.DebugSetting"/>), o eroare fără conținut își arată pagina, iar
        /// fișierele din <c>build/</c> se servesc la <c>/build</c>, și fără cont.
        /// </summary>
        public WebApplication UseTmsPages()
        {
            if (!app.Configuration.GetValue<bool>(ErrorPage.DebugSetting))
            {
                app.UseExceptionHandler("/errors/500");
            }
            app.UseStatusCodePagesWithReExecute("/errors/{0}");
            if (app.Services.GetRequiredService<Vite>().BuildFiles() is { } files)
            {
                app.UseStaticFiles(files);
            }

            return app;
        }
    }
}
