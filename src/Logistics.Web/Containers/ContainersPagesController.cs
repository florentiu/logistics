using Logistics.Domain.Containers;
using Logistics.Web.Accounts;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Web.Containers;

/// <summary>
/// Paginile Containere: lista (cu adăugarea unui cod), harta, un container (drumul pe porturi) și
/// sursele, randate pe server (<c>Assets/pages/containers.js</c> face pașii prin
/// <see cref="ContainersApiController"/>).
/// </summary>
public sealed class ContainersPagesController(ContainerService containers, TimeProvider clock, IAuthorizationService authorization) : Controller
{
    /// <summary>Containerele: cele urmărite întâi, apoi după ETA, pe pagini (<c>?page=</c>).</summary>
    [HttpGet("containers")]
    public async Task<IActionResult> IndexAsync(CancellationToken cancellationToken)
    {
        var all = await containers.AllAsync(cancellationToken);
        var pager = Pager.For(Request, all.Count);
        var shown = pager.OnPage(all);
        var events = await containers.EventsAsync([.. shown.Select(container => container.Id!.Value)], cancellationToken);
        var now = clock.GetLocalNow();

        ViewData["Title"] = "Containere";

        return View("~/Views/Containers/Index.cshtml", new ContainersPage(
            [.. shown.Select(container => ContainerView.Of(container, events.GetValueOrDefault(container.Id!.Value, []), containers.KnownSources, now))],
            all.Count(container => container.Active),
            pager));
    }

    /// <summary>Harta: unde e fiecare container pe drum (datele vin din <c>GET /api/containers/map</c>).</summary>
    [HttpGet("containers/map")]
    public IActionResult Map()
    {
        ViewData["Title"] = "Harta containerelor";

        return View("~/Views/Containers/Map.cshtml");
    }

    /// <summary>Sursele: ordinea, limita lunară și cheile (le schimbă doar administratorul).</summary>
    [HttpGet("containers/sources")]
    public async Task<IActionResult> SourcesAsync(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Surse containere";

        return View("~/Views/Containers/Sources.cshtml", new SourcesPage(
            await containers.SourcesAsync(cancellationToken),
            (await authorization.AuthorizeAsync(User, Permissions.ChangeSettings)).Succeeded));
    }

    /// <summary>Un container: unde e, drumul pe porturi și toate evenimentele.</summary>
    [HttpGet("containers/{number}")]
    public async Task<IActionResult> DetailAsync(string number, CancellationToken cancellationToken)
    {
        TrackedContainer container;
        try
        {
            container = await containers.GetAsync(number, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidContainerException or ContainerNotFoundException)
        {
            return NotFound();
        }
        var events = await containers.EventsAsync([container.Id!.Value], cancellationToken);

        ViewData["Title"] = $"Container {container.Number}";

        return View("~/Views/Containers/Detail.cshtml", ContainerView.Of(container, events.GetValueOrDefault(container.Id.Value, []), containers.KnownSources, clock.GetLocalNow()));
    }
}

/// <summary>Lista containerelor, pe pagini.</summary>
/// <param name="Containers">Containerele paginii.</param>
/// <param name="Active">Câte sunt urmărite (din toate paginile); celelalte sunt oprite.</param>
/// <param name="Pager">Paginarea tuturor containerelor.</param>
public sealed record ContainersPage(IReadOnlyList<ContainerView> Containers, int Active, Pager Pager);

/// <summary>Pagina surselor: fiecare sursă știută și dacă omul le poate schimba.</summary>
public sealed record SourcesPage(IReadOnlyList<SourceState> Sources, bool CanEdit);
