using Logistics.Platform.Attention;
using Logistics.Platform.Search;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Logistics.Platform.Modules;

public static class ModuleServices
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Modulele: lista lor (verificată acum), legăturile fiecăruia, permisiunile lor, sursele
        /// de căutare și de „De rezolvat”, alegerea firmei și 404 pentru controller-ele unui
        /// modul oprit. Lista o dă gazda (<c>InstalledModules</c>).
        /// </summary>
        public IServiceCollection AddModules(IReadOnlyList<Module> modules)
        {
            var catalog = new ModuleCatalog(modules);
            services.AddSingleton(catalog);
            services.AddScoped<ModuleChoice>();
            services.AddScoped(provider =>
            {
                var choice = provider.GetRequiredService<ModuleChoice>();

                return new EnabledModules(catalog, choice.LoadAsync);
            });
            services.Configure<MvcOptions>(options => options.Conventions.Add(new ModuleRoutes(catalog)));
            services.AddAuthorization(options =>
            {
                foreach (var (permission, policy) in catalog.All.SelectMany(m => m.Permissions))
                {
                    options.AddPolicy(permission, policy);
                }
            });

            foreach (var module in catalog.All)
            {
                module.Register(services);
                foreach (var source in module.Search.Concat(module.Attention))
                {
                    services.TryAddScoped(source);
                }
            }
            services.AddScoped<AppSearch>();
            services.AddScoped<AttentionCenter>();

            return services;
        }
    }
}
