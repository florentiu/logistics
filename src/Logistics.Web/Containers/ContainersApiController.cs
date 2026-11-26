using System.Text.Json.Nodes;
using Logistics.Domain.Containers;
using Logistics.Web.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.Containers;

/// <summary>
/// Urmărirea containerelor maritime:
/// <code>
/// GET    /api/containers                     toate, cu drumul fiecăruia
/// GET    /api/containers/{cod}               unul, cu drumul și evenimentele
/// POST   /api/containers         { number }  îl urmărește și întreabă sursele acum
/// POST   /api/containers/{cod}/refresh       întreabă sursa acum
/// DELETE /api/containers/{cod}               nu-l mai urmărește
/// GET    /api/containers/map                 harta celor pe drum (GeoJSON): drumul parcurs, cel rămas, unde sunt acum
/// GET    /api/containers/sources             sursele: ordinea, limita lunară, dacă au cheie
/// PUT    /api/containers/sources { sources: [{ source, monthlyLimit }], keys: { source: cheie } }   (administratorul)
/// </code>
/// Un cod greșit: 422; un container neurmărit: 404; ProblemDetails cu mesajul pentru om.
/// </summary>
[ApiController]
[Route("api/containers")]
public sealed class ContainersApiController(ContainerService containers, ISeaRoutes routes, TimeProvider clock) : Controller
{
    [HttpGet]
    public async Task<IActionResult> ListAsync(CancellationToken cancellationToken)
    {
        var all = await containers.AllAsync(cancellationToken);
        var events = await containers.EventsAsync([.. all.Select(container => container.Id!.Value)], cancellationToken);
        var now = clock.GetLocalNow();

        return Json(new JsonObject
        {
            ["containers"] = new JsonArray([.. all.Select(container => (JsonNode)ContainerJson.Container(
                ContainerView.Of(container, events.GetValueOrDefault(container.Id!.Value, []), containers.KnownSources, now)))]),
        });
    }

    [HttpGet("map")]
    public async Task<IActionResult> MapAsync(CancellationToken cancellationToken)
    {
        var all = await containers.AllAsync(cancellationToken);
        var events = await containers.EventsAsync([.. all.Select(container => container.Id!.Value)], cancellationToken);
        var now = clock.GetLocalNow();

        return Json(ContainerJson.Map(
            all.Select(container => ContainerView.Of(container, events.GetValueOrDefault(container.Id!.Value, []), containers.KnownSources, now)),
            routes,
            now));
    }

    [HttpGet("{number}")]
    public Task<IActionResult> ShowAsync(string number, CancellationToken cancellationToken) =>
        AttemptAsync(() => containers.GetAsync(number, cancellationToken), cancellationToken);

    [HttpPost]
    public Task<IActionResult> AddAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AddContainerRequest? request, CancellationToken cancellationToken) =>
        AttemptAsync(() => containers.AddAsync(request?.Number ?? "", cancellationToken), cancellationToken);

    [HttpPost("{number}/refresh")]
    public Task<IActionResult> RefreshAsync(string number, CancellationToken cancellationToken) =>
        AttemptAsync(() => containers.RefreshAsync(number, cancellationToken), cancellationToken);

    [HttpDelete("{number}")]
    public Task<IActionResult> StopAsync(string number, CancellationToken cancellationToken) =>
        AttemptAsync(() => containers.StopAsync(number, cancellationToken), cancellationToken);

    [HttpGet("sources")]
    public async Task<IActionResult> SourcesAsync(CancellationToken cancellationToken) =>
        Json(new JsonObject
        {
            ["sources"] = new JsonArray([.. (await containers.SourcesAsync(cancellationToken)).Select(state => (JsonNode)ContainerJson.Source(state))]),
        });

    [HttpPut("sources")]
    [Authorize(Permissions.ChangeSettings)]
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

        return await SourcesAsync(cancellationToken);
    }

    // pasul, apoi containerul cu drumul și evenimentele lui; codul greșit și containerul neurmărit au statusul lor
    private async Task<IActionResult> AttemptAsync(Func<Task<TrackedContainer>> step, CancellationToken cancellationToken)
    {
        try
        {
            var container = await step();
            var events = await containers.EventsAsync([container.Id!.Value], cancellationToken);

            return Json(new JsonObject
            {
                ["container"] = ContainerJson.Container(
                    ContainerView.Of(container, events.GetValueOrDefault(container.Id.Value, []), containers.KnownSources, clock.GetLocalNow()),
                    events: true),
            });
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
