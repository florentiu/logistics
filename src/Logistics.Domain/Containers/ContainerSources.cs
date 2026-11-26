using Logistics.Domain.Shared;

namespace Logistics.Domain.Containers;

/// <summary>
/// Pe ce sursă întrebăm de un container (Strategy, cu Chain of Responsibility pentru unul nou):
/// <list type="bullet">
/// <item>Un container rămâne la sursa care l-a luat: reîntrebarea e gratuită, un container nou
/// consumă din cota contului. Doar dacă sursa lui nu mai primește cheia (sau a fost scoasă din
/// setări), îl ia următoarea.</item>
/// <item>Unul nou încearcă sursele în ordinea din setări. Se sar cele care au luat deja în luna
/// asta (ora României) cât le e limita, și cele care nu-l au, nu mai au cotă sau n-au cheia.
/// Prima care îl găsește (sau îl primește, cu datele mai târziu) îl ia.</item>
/// <item>Dacă o sursă nu răspunde acum, nu trecem la următoarea: ar lua și ea din cotă pentru o
/// pană de moment. Containerul se întreabă din nou la rândul următor.</item>
/// </list>
/// </summary>
public sealed class ContainerSources(IEnumerable<IContainerSource> sources, IContainerSettings settings, IContainerRepository containers, TimeProvider clock)
{
    private readonly IReadOnlyList<IContainerSource> known = [.. sources];

    /// <summary>Sursele pe care le știe aplicația (câte un adaptor fiecare), folosite sau nu.</summary>
    public IReadOnlyList<IContainerSource> Known => known;

    /// <summary>Începutul lunii de acum, în ora României: de aici se numără limitele lunare.</summary>
    public DateTimeOffset MonthStart
    {
        get
        {
            var now = clock.GetLocalNow();

            return RomanianClock.At(new DateTime(now.Year, now.Month, 1));
        }
    }

    /// <summary>Răspunsul pentru container și sursa care l-a dat (null: nicio sursă nu l-a luat).</summary>
    public async Task<(SourceAnswer Answer, IContainerSource? Source)> AskAsync(TrackedContainer container, CancellationToken cancellationToken = default)
    {
        var chosen = (await settings.LoadAsync(cancellationToken).ConfigureAwait(false)).Sources
            .Select(choice => (Choice: choice, Source: known.FirstOrDefault(source => source.Key == choice.Source)))
            .Where(pair => pair.Source is not null)
            .Select(pair => (pair.Choice, Source: pair.Source!))
            .ToList();
        if (chosen.Count == 0)
        {
            return (new SourceAnswer(SourceResult.NoAccess, "Nicio sursă aleasă: Containere → Surse."), null);
        }

        IContainerSource? left = null;
        if (container.Source is { } current && chosen.Find(pair => pair.Source.Key == current).Source is { } own)
        {
            var answer = await own.TrackAsync(container.Number, cancellationToken).ConfigureAwait(false);
            if (answer.Result != SourceResult.NoAccess)
            {
                return (answer, own);
            }
            left = own;
        }

        List<SourceAnswer> refusals = [];
        foreach (var (choice, source) in chosen.Where(pair => pair.Source != left))
        {
            if (choice.MonthlyLimit is { } limit && await containers.TakenSinceAsync(source.Key, MonthStart, cancellationToken).ConfigureAwait(false) >= limit)
            {
                refusals.Add(new SourceAnswer(SourceResult.LimitReached, $"{source.Name}: a luat deja {limit} containere noi luna asta (limita din Surse)."));
                continue;
            }
            var answer = await source.TrackAsync(container.Number, cancellationToken).ConfigureAwait(false);
            if (answer.Result is SourceResult.Found or SourceResult.Pending)
            {
                return (answer, source);
            }
            if (answer.Result == SourceResult.Unavailable)
            {
                return (answer, null);
            }
            refusals.Add(answer);
        }

        return (Refused(refusals), null);
    }

    // niciuna nu l-a luat: „negăsit” dacă măcar una l-a căutat, altfel de ce nu s-a putut căuta
    private static SourceAnswer Refused(List<SourceAnswer> refusals)
    {
        var result = refusals.Any(r => r.Result == SourceResult.NotFound) ? SourceResult.NotFound
            : refusals.Any(r => r.Result == SourceResult.LimitReached) ? SourceResult.LimitReached
            : SourceResult.NoAccess;

        return new SourceAnswer(result, string.Join(" ", refusals.Select(r => r.Message)));
    }
}
