using System.Text.Json.Nodes;
using Logistics.Platform.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Platform.Attention;

/// <summary>
/// Tot ce e de rezolvat acum, din modulele pornite: cele critice întâi, apoi cele de azi, apoi
/// cele de urmărit (în fiecare grupă, în ordinea modulelor). Îl arată bara de sus (excepțiile)
/// și panoul principal.
/// </summary>
public sealed class AttentionCenter(EnabledModules modules, IServiceProvider services)
{
    public async Task<IReadOnlyList<AttentionItem>> ItemsAsync(CancellationToken cancellationToken = default)
    {
        List<AttentionItem> items = [];
        foreach (var type in await modules.AttentionSourcesAsync(cancellationToken).ConfigureAwait(false))
        {
            items.AddRange(await ((IAttentionSource)services.GetRequiredService(type)).ItemsAsync(cancellationToken).ConfigureAwait(false));
        }

        return [.. items.OrderBy(i => i.Severity)]; // stabil, ca usort
    }

    /// <summary>Câte sunt din fiecare gravitate: critical, warning, info.</summary>
    public static JsonObject Counts(IReadOnlyList<AttentionItem> items) =>
        new(Enum.GetValues<Severity>().Select(s => KeyValuePair.Create(s.Value, (JsonNode?)items.Count(i => i.Severity == s))));
}
