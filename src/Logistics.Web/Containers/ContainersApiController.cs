using Logistics.Domain.Containers;
using Logistics.Web.Accounts;
using Logistics.Web.Shell;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.Containers;

/// <summary>
/// Urmărirea containerelor maritime:
/// <code>
/// GET    /api/containers?page=               cele urmărite întâi, apoi după ETA, pe pagini
/// GET    /api/containers/{cod}               unul, cu drumul pe porturi
/// POST   /api/containers         { number }  îl urmărește și întreabă sursele acum
/// POST   /api/containers/{cod}/refresh       întreabă sursa acum
/// DELETE /api/containers/{cod}               nu-l mai urmărește
/// GET    /api/containers/map                 harta celor pe drum: drumul parcurs, cel rămas, unde sunt acum, porturile
/// GET    /api/containers/sources             sursele: ordinea, limita lunară, dacă au cheie
/// PUT    /api/containers/sources { sources: [{ source, monthlyLimit }], keys: { source: cheie } }   (administratorul)
/// </code>
/// Un cod greșit: 422; un container neurmărit: 404; ProblemDetails cu mesajul pentru om.
/// </summary>
[ApiController]
[Route("api/containers")]
public sealed class ContainersApiController(ContainerService containers, ISeaRoutes routes, TimeProvider clock, IAuthorizationService authorization) : ControllerBase
{
    [HttpGet]
    public async Task<ContainersResponse> ListAsync([FromQuery] int page = 1, CancellationToken cancellationToken = default)
    {
        var all = await containers.AllAsync(cancellationToken);
        var per = Pager.DefaultPerPage;
        var current = Math.Clamp(page, 1, Math.Max((all.Count + per - 1) / per, 1));
        List<TrackedContainer> shown = [.. all.Skip((current - 1) * per).Take(per)];

        return new ContainersResponse(
            [.. (await ViewsAsync(shown, cancellationToken)).Select(ContainerEntry.From)],
            all.Count(container => container.Active),
            current,
            per,
            all.Count);
    }

    [HttpGet("map")]
    public async Task<ContainersMapResponse> MapAsync(CancellationToken cancellationToken) =>
        ContainersMapResponse.Of(await ViewsAsync(await containers.AllAsync(cancellationToken), cancellationToken), routes, clock.GetLocalNow());

    [HttpGet("{number}")]
    [ProducesResponseType<ContainerResponse>(StatusCodes.Status200OK)]
    public Task<IActionResult> ShowAsync(string number, CancellationToken cancellationToken) =>
        AttemptAsync(() => containers.GetAsync(number, cancellationToken), cancellationToken);

    [HttpPost]
    [ProducesResponseType<ContainerResponse>(StatusCodes.Status200OK)]
    public Task<IActionResult> AddAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AddContainerRequest? request, CancellationToken cancellationToken) =>
        AttemptAsync(() => containers.AddAsync(request?.Number ?? "", cancellationToken), cancellationToken);

    [HttpPost("{number}/refresh")]
    [ProducesResponseType<ContainerResponse>(StatusCodes.Status200OK)]
    public Task<IActionResult> RefreshAsync(string number, CancellationToken cancellationToken) =>
        AttemptAsync(() => containers.RefreshAsync(number, cancellationToken), cancellationToken);

    [HttpDelete("{number}")]
    [ProducesResponseType<ContainerResponse>(StatusCodes.Status200OK)]
    public Task<IActionResult> StopAsync(string number, CancellationToken cancellationToken) =>
        AttemptAsync(() => containers.StopAsync(number, cancellationToken), cancellationToken);

    [HttpGet("sources")]
    public async Task<SourcesResponse> SourcesAsync(CancellationToken cancellationToken) => new(
        [.. (await containers.SourcesAsync(cancellationToken)).Select(SourceEntry.From)],
        (await authorization.AuthorizeAsync(User, Permissions.ChangeSettings)).Succeeded);

    [HttpPut("sources")]
    [Authorize(Permissions.ChangeSettings)]
    [ProducesResponseType<SourcesResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveSourcesAsync([FromBody] SourcesRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await containers.SaveSourcesAsync(
                [.. (request.Sources ?? []).Select(choice => new SourceChoice(choice.Source ?? "", choice.MonthlyLimit))],
                request.Keys ?? new Dictionary<string, string>(),
                cancellationToken);
        }
        catch (InvalidContainerException exception)
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
        }

        return Ok(await SourcesAsync(cancellationToken));
    }

    // containerele, fiecare cu drumul lui (din evenimente)
    private async Task<IReadOnlyList<ContainerView>> ViewsAsync(IReadOnlyList<TrackedContainer> list, CancellationToken cancellationToken)
    {
        var events = await containers.EventsAsync([.. list.Select(container => container.Id!.Value)], cancellationToken);
        var now = clock.GetLocalNow();

        return [.. list.Select(container => ContainerView.Of(container, events.GetValueOrDefault(container.Id!.Value, []), containers.KnownSources, now))];
    }

    // pasul, apoi containerul cu drumul lui; codul greșit și containerul neurmărit au statusul lor
    private async Task<IActionResult> AttemptAsync(Func<Task<TrackedContainer>> step, CancellationToken cancellationToken)
    {
        try
        {
            var container = await step();

            return Ok(ContainerResponse.From((await ViewsAsync([container], cancellationToken))[0]));
        }
        catch (InvalidContainerException exception)
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status422UnprocessableEntity);
        }
        catch (ContainerNotFoundException exception)
        {
            return Problem(detail: exception.Message, statusCode: StatusCodes.Status404NotFound);
        }
    }
}

/// <summary>Codul containerului de urmărit, cum l-a scris omul.</summary>
public sealed record AddContainerRequest(string? Number);

/// <summary>Sursele folosite, în ordine, și cheile API noi (sursă → cheie; o cheie lipsă rămâne cum era).</summary>
public sealed record SourcesRequest(IReadOnlyList<SourceChoiceRequest>? Sources, Dictionary<string, string>? Keys);

public sealed record SourceChoiceRequest(string? Source, int? MonthlyLimit);
