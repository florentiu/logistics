using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Filters;
using Tms.Web.Infrastructure;

namespace Tms.Web.Modules;

/// <summary>
/// Lasă cererea să treacă doar dacă modulul e pornit. Un modul oprit nu există pentru firmă:
/// 404, ca orice adresă necunoscută (în API: <c>{"error": "Pagina nu există."}</c>).
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class RequireModuleAttribute(string module) : Attribute, IAsyncResourceFilter
{
    public const string NotFound = "Pagina nu există.";

    public string Module { get; } = module;

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var modules = context.HttpContext.RequestServices.GetRequiredService<EnabledModules>();
        if (await modules.IsEnabledAsync(Module, context.HttpContext.RequestAborted).ConfigureAwait(false))
        {
            await next().ConfigureAwait(false);

            return;
        }

        context.Result = context.HttpContext.Request.WantsJson
            ? new JsonResult(new { error = NotFound }) { StatusCode = StatusCodes.Status404NotFound }
            : new NotFoundResult();
    }
}

/// <summary>
/// Controller-ele din folderul unui modul (namespace-ul lui) sunt ale lui: primesc
/// <see cref="RequireModuleAttribute"/>, ca rutele din grupul „module:id” din Laravel. Un
/// controller dintr-un folder de modul care nu e în listă oprește pornirea.
/// </summary>
public sealed class ModuleRoutes(ModuleCatalog catalog) : IControllerModelConvention
{
    private const string Root = "Tms.Web.Modules.";

    public void Apply(ControllerModel controller)
    {
        var name = controller.ControllerType.Namespace ?? "";
        if (!name.StartsWith(Root, StringComparison.Ordinal))
        {
            return; // platforma: Http/Controllers
        }

        var module = catalog.All.FirstOrDefault(m => m.GetType().Namespace is { } own && (name == own || name.StartsWith(own + ".", StringComparison.Ordinal)))
            ?? throw new InvalidOperationException($"Controller-ul {controller.ControllerType.FullName} e în folderul unui modul care nu e în lista modulelor.");
        if (module.Optional)
        {
            controller.Filters.Add(new RequireModuleAttribute(module.Id));
        }
    }
}
