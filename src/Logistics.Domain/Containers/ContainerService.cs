using System.Text.Json.Nodes;
using Logistics.Domain.History;
using Logistics.Domain.Shared;

namespace Logistics.Domain.Containers;

/// <summary>Cum stă o sursă: dacă e folosită (locul ei în ordine), limita lunară, dacă are cheie și câte a luat luna asta.</summary>
public sealed record SourceState(IContainerSource Source, int? Position, int? MonthlyLimit, bool HasKey, int TakenThisMonth);

/// <summary>
/// Urmărirea containerelor maritime: omul pune codul, sursele (<see cref="ContainerSources"/>)
/// aduc linia, porturile, ETA-ul și evenimentele, iar aplicația le întreabă din nou periodic
/// (<see cref="TrackDueAsync"/>, din <c>ContainerTracking</c>) până când containerul iese din
/// terminalul de destinație.
/// </summary>
/// <remarks>
/// Întrebarea sursei (HTTP) se face în afara unității de lucru; după ea, containerul și
/// evenimentele se salvează împreună sau deloc. Un container pus, dar neîntrebat încă (aplicația a
/// căzut între cele două), îl ia urmărirea periodică.
/// </remarks>
public sealed class ContainerService(
    IContainerRepository containers,
    ContainerSources sources,
    IContainerSettings settings,
    ISecrets secrets,
    IUnitOfWork unitOfWork,
    HistoryLog history,
    TimeProvider clock,
    ICurrentUser user)
{
    /// <summary>
    /// Pune containerul la urmărit și întreabă sursele de el. Unul urmărit deja se întoarce așa cum
    /// e; unul oprit se urmărește din nou.
    /// </summary>
    /// <exception cref="InvalidContainerException">Codul nu e al unui container.</exception>
    public async Task<TrackedContainer> AddAsync(string text, CancellationToken cancellationToken = default)
    {
        var number = ContainerNumber.Parse(text);
        var existing = await containers.FindAsync(number, cancellationToken).ConfigureAwait(false);
        if (existing is { Active: true })
        {
            return existing;
        }

        var added = await unitOfWork.RunAsync(
            async () =>
            {
                var container = await containers.SaveAsync(
                    existing is null ? TrackedContainer.New(number, user.Actor.Name, clock.GetLocalNow()) : existing with { Active = true },
                    cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.ContainerAdded, number.Value, null, cancellationToken).ConfigureAwait(false);

                return container;
            },
            cancellationToken).ConfigureAwait(false);

        return await TrackAsync(added, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Întreabă sursa acum, fără să aștepte ora cerută de ea.</summary>
    /// <exception cref="ContainerNotFoundException">Containerul nu e urmărit.</exception>
    public async Task<TrackedContainer> RefreshAsync(string text, CancellationToken cancellationToken = default) =>
        await TrackAsync(await GetAsync(text, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);

    /// <summary>Nu-l mai urmărește (rămâne în listă, cu ce știa).</summary>
    /// <exception cref="ContainerNotFoundException">Containerul nu e urmărit.</exception>
    public Task<TrackedContainer> StopAsync(string text, CancellationToken cancellationToken = default) =>
        unitOfWork.RunAsync(
            async () =>
            {
                var container = await GetAsync(text, cancellationToken).ConfigureAwait(false);
                var stopped = await containers.SaveAsync(container with { Active = false }, cancellationToken).ConfigureAwait(false);
                await history.RecordAsync(HistoryAction.ContainerStopped, container.Number.Value, null, cancellationToken).ConfigureAwait(false);

                return stopped;
            },
            cancellationToken);

    /// <summary>
    /// Întreabă sursele de containerele care au nevoie (<see cref="TrackedContainer.IsDue"/>). Unul
    /// schimbat între timp (oprit de un om) se lasă pe data viitoare. Întoarce câte s-au întrebat.
    /// </summary>
    public async Task<int> TrackDueAsync(CancellationToken cancellationToken = default)
    {
        var due = await containers.DueAsync(clock.GetLocalNow(), cancellationToken).ConfigureAwait(false);
        var asked = 0;
        foreach (var container in due)
        {
            try
            {
                await TrackAsync(container, cancellationToken).ConfigureAwait(false);
                asked++;
            }
            catch (ConcurrentChangeException)
            {
                // salvat între timp de altcineva: îl ia rândul următor, cu ce e în bază atunci
            }
        }

        return asked;
    }

    public Task<IReadOnlyList<TrackedContainer>> AllAsync(CancellationToken cancellationToken = default) => containers.AllAsync(cancellationToken);

    /// <summary>Containerul și evenimentele lui.</summary>
    /// <exception cref="InvalidContainerException">Codul nu e al unui container.</exception>
    /// <exception cref="ContainerNotFoundException">Containerul nu e urmărit.</exception>
    public async Task<(TrackedContainer Container, IReadOnlyList<ContainerEvent> Events)> DetailAsync(string text, CancellationToken cancellationToken = default)
    {
        var container = await GetAsync(text, cancellationToken).ConfigureAwait(false);
        var events = await containers.EventsAsync([container.Id!.Value], cancellationToken).ConfigureAwait(false);

        return (container, events.GetValueOrDefault(container.Id.Value, []));
    }

    public Task<IReadOnlyDictionary<int, IReadOnlyList<ContainerEvent>>> EventsAsync(IReadOnlyCollection<int> containerIds, CancellationToken cancellationToken = default) =>
        containers.EventsAsync(containerIds, cancellationToken);

    /// <summary>Toate sursele știute: cele folosite întâi, în ordinea lor, apoi celelalte.</summary>
    public async Task<IReadOnlyList<SourceState>> SourcesAsync(CancellationToken cancellationToken = default)
    {
        var chosen = (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Sources;
        List<SourceState> states = [];
        foreach (var source in sources.Known)
        {
            var index = chosen.ToList().FindIndex(choice => choice.Source == source.Key);
            states.Add(new SourceState(
                source,
                index < 0 ? null : index + 1,
                index < 0 ? null : chosen[index].MonthlyLimit,
                await secrets.GetAsync(ContainerSettings.SecretName(source.Key), cancellationToken).ConfigureAwait(false) is not null,
                await containers.TakenSinceAsync(source.Key, sources.MonthStart, cancellationToken).ConfigureAwait(false)));
        }

        return [.. states.OrderBy(state => state.Position ?? int.MaxValue)];
    }

    /// <summary>Sursele folosite, în ordine, și cheile API noi (sursă → cheie; cele lipsă rămân cum erau).</summary>
    /// <exception cref="InvalidContainerException">O sursă necunoscută sau aleasă de două ori, ori o limită greșită.</exception>
    public Task SaveSourcesAsync(IReadOnlyList<SourceChoice> chosen, IReadOnlyDictionary<string, string> keys, CancellationToken cancellationToken = default)
    {
        foreach (var choice in chosen)
        {
            var source = sources.Known.FirstOrDefault(s => s.Key == choice.Source)
                ?? throw new InvalidContainerException($"Nu există sursa „{choice.Source}”.");
            if (chosen.Count(c => c.Source == choice.Source) > 1)
            {
                throw new InvalidContainerException($"{source.Name} e aleasă de două ori.");
            }
            if (choice.MonthlyLimit is < 1 or > ContainerSettings.MaxMonthlyLimit)
            {
                throw new InvalidContainerException($"{source.Name}: limita lunară e între 1 și {RomanianFormat.Count(ContainerSettings.MaxMonthlyLimit)}, sau goală (fără limită).");
            }
        }
        if (keys.Keys.FirstOrDefault(key => sources.Known.All(source => source.Key != key)) is { } unknown)
        {
            throw new InvalidContainerException($"Nu există sursa „{unknown}”.");
        }

        return unitOfWork.RunAsync(
            async () =>
            {
                await settings.SaveAsync(new ContainerSettings(chosen), cancellationToken).ConfigureAwait(false);
                foreach (var (source, key) in keys.Where(pair => pair.Value.Trim().Length > 0))
                {
                    await secrets.SetAsync(ContainerSettings.SecretName(source), key.Trim(), cancellationToken).ConfigureAwait(false);
                }
                await history.RecordAsync(HistoryAction.ContainerSourcesChanged, "Surse", new JsonObject
                {
                    ["sources"] = new JsonArray([.. chosen.Select(choice => (JsonNode?)Describe(choice))]),
                }, cancellationToken).ConfigureAwait(false);

                return true;
            },
            cancellationToken);
    }

    private string Describe(SourceChoice choice)
    {
        var name = sources.Known.First(source => source.Key == choice.Source).Name;

        return choice.MonthlyLimit is { } limit ? $"{name} ({limit}/lună)" : name;
    }

    private async Task<TrackedContainer> GetAsync(string text, CancellationToken cancellationToken)
    {
        var number = ContainerNumber.Parse(text);

        return await containers.FindAsync(number, cancellationToken).ConfigureAwait(false)
            ?? throw new ContainerNotFoundException($"Containerul {number} nu e urmărit.");
    }

    private async Task<TrackedContainer> TrackAsync(TrackedContainer container, CancellationToken cancellationToken)
    {
        var (answer, source) = await sources.AskAsync(container, cancellationToken).ConfigureAwait(false);
        var answered = container.Answered(answer, source?.Key, clock.GetLocalNow());

        return await unitOfWork.RunAsync(
            async () =>
            {
                var saved = await containers.SaveAsync(answered, cancellationToken).ConfigureAwait(false);
                if (answer.Track is { } track)
                {
                    await containers.ReplaceEventsAsync(saved.Id!.Value, track.Events, cancellationToken).ConfigureAwait(false);
                }

                return saved;
            },
            cancellationToken).ConfigureAwait(false);
    }
}
