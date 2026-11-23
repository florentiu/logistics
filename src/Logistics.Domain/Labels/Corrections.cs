using System.Collections.ObjectModel;
using System.Text.Json.Nodes;

namespace Logistics.Domain.Labels;

/// <summary>
/// Câmpurile corectate de mână pentru o comandă sau pentru un colet: cheia din
/// <see cref="LabelField"/> → ce s-a scris. Câmpurile care nu (mai) există se lasă deoparte.
/// </summary>
public sealed class CorrectedFields
{
    private CorrectedFields(IReadOnlyDictionary<string, string> values) => Values = values;

    public IReadOnlyDictionary<string, string> Values { get; }

    public static CorrectedFields None { get; } = new(new ReadOnlyDictionary<string, string>(new OrderedDictionary<string, string>()));

    public bool IsEmpty => Values.Count == 0;

    /// <summary>Doar câmpurile cunoscute, în ordinea în care vin.</summary>
    public static CorrectedFields Of(IEnumerable<KeyValuePair<string, string>> values) =>
        new(new ReadOnlyDictionary<string, string>(new OrderedDictionary<string, string>(values.Where(v => LabelField.TryFrom(v.Key) is not null))));

    /// <summary>Aceste corecturi, completate cu cele din <paramref name="other"/> (la același câmp rămâne valoarea de aici).</summary>
    public CorrectedFields Plus(CorrectedFields other)
    {
        var values = new OrderedDictionary<string, string>(Values);
        foreach (var (key, value) in other.Values)
        {
            values.TryAdd(key, value);
        }

        return new CorrectedFields(new ReadOnlyDictionary<string, string>(values));
    }

    /// <summary>Documentul salvat: câmp → text.</summary>
    public JsonObject ToJson() => new(Values.Select(v => KeyValuePair.Create(v.Key, (JsonNode?)v.Value)));
}

/// <summary>Corecturile trimise din formularul unei foi, curățate și verificate.</summary>
public sealed class CorrectionForm
{
    private const int MaxLength = 150;

    private CorrectionForm(IReadOnlyDictionary<string, string> values, IReadOnlyDictionary<string, string> errors)
    {
        Values = values;
        Errors = errors;
    }

    /// <summary>Câmp → valoarea bună, scrisă mereu la fel (doar câmpurile cunoscute, în ordinea lor; cele greșite sunt în <see cref="Errors"/>).</summary>
    public IReadOnlyDictionary<string, string> Values { get; }

    /// <summary>Câmp → ce nu e în regulă.</summary>
    public IReadOnlyDictionary<string, string> Errors { get; }

    public bool IsValid => Errors.Count == 0;

    /// <param name="input">Câmp → valoare, cum vine din formular (câmpurile necunoscute se lasă deoparte).</param>
    public static CorrectionForm Submit(IReadOnlyDictionary<string, string> input)
    {
        var values = new OrderedDictionary<string, string>();
        var errors = new OrderedDictionary<string, string>();
        foreach (var field in Enum.GetValues<LabelField>())
        {
            if (!input.TryGetValue(field.Value, out var sent))
            {
                continue;
            }
            var value = sent.Trim();
            if ((value.Length > MaxLength ? $"Cel mult {MaxLength} de caractere." : field.Error(value)) is { } error)
            {
                errors[field.Value] = error;
                continue;
            }
            values[field.Value] = field.Normalized(value);
        }

        return new CorrectionForm(new ReadOnlyDictionary<string, string>(values), new ReadOnlyDictionary<string, string>(errors));
    }
}

/// <summary>
/// Corecturile de mână ale foilor. Cheia e comanda („CMD-30337”: se aplică tuturor coletelor)
/// sau coletul („CMD-30337-03”).
/// </summary>
public interface ILabelOverrideRepository
{
    /// <summary>Cheie → câmpurile corectate (doar cheile care au).</summary>
    Task<IReadOnlyDictionary<string, CorrectedFields>> FindAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default);

    Task InsertAsync(string key, CorrectedFields fields, DateTimeOffset at, CancellationToken cancellationToken = default);

    Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken = default);

    /// <summary>Toate cheile cu corecturi.</summary>
    Task<IReadOnlyList<string>> KeysAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Corecturile de mână ale foilor: câmpurile de comandă se păstrează pentru toată comanda, cele
/// de colet doar pentru el (<see cref="ILabelOverrideRepository"/>).
/// </summary>
public sealed class LabelCorrections(ILabelOverrideRepository overrides, TimeProvider clock)
{
    /// <summary>Foile unei comenzi, cu corecturile salvate.</summary>
    public async Task<IReadOnlyList<ParcelLabel>> ApplyToAsync(IReadOnlyList<ParcelLabel> labels, CancellationToken cancellationToken = default)
    {
        if (labels.Count == 0)
        {
            return [];
        }
        var order = labels[0].Order;
        var saved = await overrides.FindAsync([order, .. labels.Select(l => l.Code)], cancellationToken).ConfigureAwait(false);
        var forOrder = saved.GetValueOrDefault(order) ?? CorrectedFields.None;

        // întâi ce s-a corectat pe toată comanda, apoi ce s-a corectat doar pe colet
        return [.. labels.Select(l => l.With(forOrder.Plus(saved.GetValueOrDefault(l.Code) ?? CorrectedFields.None).Values))];
    }

    /// <summary>Salvează ce diferă de foaia automată, fiecare câmp pe nivelul lui.</summary>
    /// <param name="auto">Foaia automată.</param>
    /// <param name="values">Câmp → valoare (vezi <see cref="CorrectionForm"/>).</param>
    /// <param name="cancellationToken">Oprește salvarea.</param>
    public async Task SaveAsync(ParcelLabel auto, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken = default)
    {
        var byLevel = new Dictionary<LabelLevel, OrderedDictionary<string, string>>();
        foreach (var (key, value) in values)
        {
            if (LabelField.TryFrom(key) is { } field && auto.Get(field) != value)
            {
                if (!byLevel.TryGetValue(field.Level, out var fields))
                {
                    byLevel[field.Level] = fields = [];
                }
                fields[key] = value;
            }
        }

        foreach (var level in Enum.GetValues<LabelLevel>())
        {
            var key = level.KeyFor(auto);
            var fields = CorrectedFields.Of(byLevel.GetValueOrDefault(level) ?? []);
            await overrides.DeleteAsync([key], cancellationToken).ConfigureAwait(false);
            if (!fields.IsEmpty)
            {
                await overrides.InsertAsync(key, fields, clock.GetLocalNow(), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Șterge corecturile coletului și pe cele ale comenzii lui.</summary>
    public Task ResetAsync(string order, int n, CancellationToken cancellationToken = default) =>
        overrides.DeleteAsync([order, new ParcelCode(order, n).ToString()], cancellationToken);

    /// <summary>Comenzile și coletele care au corecturi.</summary>
    public Task<IReadOnlyList<string>> EditedKeysAsync(CancellationToken cancellationToken = default) => overrides.KeysAsync(cancellationToken);
}
