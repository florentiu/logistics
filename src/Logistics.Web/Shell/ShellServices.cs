using System.Text.Encodings.Web;
using System.Text.Unicode;
using Logistics.Web.Http.Controllers;
using Logistics.Web.Infrastructure;
using Microsoft.Extensions.WebEncoders;

namespace Logistics.Web.Shell;

public static class ShellServices
{
    extension(IServiceCollection services)
    {
        /// <summary>Paginile (Razor): fereastra din jurul lor (<see cref="PageFrames"/>) și interfața (<see cref="Vite"/>).</summary>
        public IServiceCollection AddPages()
        {
            services.AddSingleton(provider => Vite.From(
                provider.GetRequiredService<IWebHostEnvironment>(),
                provider.GetRequiredService<IConfiguration>()[Vite.DevServerSetting]));
            services.AddScoped<PageFrames>();
            // diacriticele rămân ca atare în HTML (Razor le-ar scrie ca &#x103;)
            services.Configure<WebEncoderOptions>(options => options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

            return services;
        }
    }

    extension(WebApplication app)
    {
        /// <summary>
        /// Paginile de eroare și fișierele: o excepție arată „Ceva n-a mers” (în Development,
        /// pagina cu excepția întreagă a ASP.NET Core), o eroare fără conținut își arată pagina
        /// (<see cref="ErrorsController"/>), iar fișierele din <c>wwwroot</c> (interfața din
        /// <c>/build</c>, favicon.ico) se servesc și fără cont.
        /// </summary>
        public WebApplication UsePages()
        {
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/errors/500");
            }
            app.UseStatusCodePagesWithReExecute("/errors/{0}");
            app.UseStaticFiles();

            return app;
        }
    }
}
