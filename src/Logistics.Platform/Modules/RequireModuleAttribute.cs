using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Platform.Modules;

/// <summary>
/// Lasă cererea să treacă doar dacă modulul e pornit. Un modul oprit nu există pentru firmă:
/// 404, ca orice adresă necunoscută (în API, ProblemDetails).
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RequireModuleAttribute(string module) : Attribute, IAsyncResourceFilter
{
    public string Module { get; } = module;

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var modules = context.HttpContext.RequestServices.GetRequiredService<EnabledModules>();
        if (await modules.IsEnabledAsync(Module, context.HttpContext.RequestAborted).ConfigureAwait(false))
        {
            await next().ConfigureAwait(false);

            return;
        }

        context.Result = new NotFoundResult();
    }
}

/// <summary>
/// Controller-ele din proiectul unui modul sunt ale lui: primesc <see cref="RequireModuleAttribute"/>.
/// Cele din gazdă sunt ale modulului <c>platform</c>, care nu se oprește. Un controller dintr-un
/// proiect de modul care nu e în listă oprește pornirea.
/// </summary>
public sealed class ModuleRoutes(ModuleCatalog catalog) : IControllerModelConvention
{
    public void Apply(ControllerModel controller)
    {
        var assembly = controller.ControllerType.Assembly;
        var module = catalog.All.FirstOrDefault(m => m.GetType().Assembly == assembly);
        if (module is null)
        {
            if (DeclaresModule(assembly))
            {
                throw new InvalidOperationException($"Controller-ul {controller.ControllerType.FullName} e în proiectul unui modul care nu e în lista modulelor.");
            }

            return; // un proiect fără modul (de exemplu paginile testelor): ca ale platformei
        }
        if (module.Optional)
        {
            controller.Filters.Add(new RequireModuleAttribute(module.Id));
        }
    }

    // proiectul unui modul: are o clasă de modul (nu în altă clasă, cum sunt cele din teste)
    private static bool DeclaresModule(System.Reflection.Assembly assembly) =>
        assembly.GetTypes().Any(type => type is { IsAbstract: false, IsNested: false } && type.IsSubclassOf(typeof(Module)));
}
