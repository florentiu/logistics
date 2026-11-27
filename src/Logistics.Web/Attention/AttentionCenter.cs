namespace Logistics.Web.Attention;

/// <summary>
/// Tot ce e de rezolvat acum, din toate sursele (<c>AddWeb</c>): cele critice întâi, apoi cele de
/// azi, apoi cele de urmărit (în fiecare grupă, în ordinea surselor). Îl arată bara de sus (excepțiile)
/// și panoul principal.
/// </summary>
public sealed class AttentionCenter(IEnumerable<IAttentionSource> sources)
{
    public async Task<IReadOnlyList<AttentionItem>> ItemsAsync(CancellationToken cancellationToken = default)
    {
        List<AttentionItem> items = [];
        foreach (var source in sources)
        {
            items.AddRange(await source.ItemsAsync(cancellationToken).ConfigureAwait(false));
        }

        return [.. items.OrderBy(i => i.Severity)]; // stabil, ca usort
    }
}
