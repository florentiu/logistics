namespace Logistics.Web.Modules.Planning.Dashboard;

/// <summary>Un widget pe care îl poate avea panoul principal.</summary>
/// <param name="Id">Cheia lui, ca în aranjarea salvată („attention”).</param>
/// <param name="Title">Titlul din antetul lui.</param>
/// <param name="MinW">Cel puțin atâtea coloane.</param>
/// <param name="MinH">Cel puțin atâtea rânduri.</param>
public sealed record DashboardWidgetKind(string Id, string Title, int MinW, int MinH);

/// <summary>Locul unui widget pe grilă: colțul din stânga sus (coloana, rândul, de la 0), lățimea și înălțimea.</summary>
public sealed record DashboardWidget(string Id, int X, int Y, int W, int H);

/// <summary>
/// Aranjarea panoului principal: ce widgeturi se văd și unde, pe o grilă de 12 coloane cu rânduri
/// de aceeași înălțime (<c>Assets/pages/dashboard.js</c>). Una pentru toată firma, o schimbă
/// administratorul. Un widget care lipsește din listă e ascuns. Indicatorii zilei nu sunt
/// widgeturi: stau mereu sus, pe un rând.
/// </summary>
public sealed record DashboardLayout(IReadOnlyList<DashboardWidget> Widgets)
{
    public const int Columns = 12;

    /// <summary>Cel mai înalt widget, în rânduri.</summary>
    public const int MaxHeight = 30;

    /// <summary>Cel mai de jos rând pe care poate începe un widget.</summary>
    public const int MaxTop = 200;

    /// <summary>Toate widgeturile, în ordinea din meniul „Adaugă widget”.</summary>
    public static IReadOnlyList<DashboardWidgetKind> Kinds { get; } =
    [
        new("attention", "De rezolvat", MinW: 3, MinH: 3),
        new("methods", "Pe metode de transport", MinW: 4, MinH: 4),
        new("fleet", "Flota proprie", MinW: 3, MinH: 3),
        new("zones", "Pe zone", MinW: 4, MinH: 4),
    ];

    /// <summary>Până o schimbă administratorul: două coloane egale.</summary>
    public static DashboardLayout Default { get; } = new(
    [
        new("attention", X: 0, Y: 0, W: 6, H: 6),
        new("methods", X: 6, Y: 0, W: 6, H: 6),
        new("fleet", X: 0, Y: 6, W: 6, H: 6),
        new("zones", X: 6, Y: 6, W: 6, H: 9),
    ]);

    public static DashboardWidgetKind? Kind(string? id) => Kinds.FirstOrDefault(kind => kind.Id == id);

    // metode, nu proprietăți: documentul (JSON-ul salvat și cel din API) e doar lista widgeturilor

    /// <summary>De sus în jos, de la stânga la dreapta: ordinea de pe telefon și pentru cititoarele de ecran.</summary>
    public IReadOnlyList<DashboardWidget> InReadingOrder() => [.. Widgets.OrderBy(widget => widget.Y).ThenBy(widget => widget.X)];

    /// <summary>Widgeturile care nu sunt pe panou.</summary>
    public IReadOnlyList<DashboardWidgetKind> Hidden() => [.. Kinds.Where(kind => Widgets.All(widget => widget.Id != kind.Id))];

    /// <summary>Fără widgeturile pe care aplicația nu le mai are (dintr-o aranjare salvată de o versiune mai veche).</summary>
    public DashboardLayout WithoutUnknown() => new([.. Widgets.Where(widget => widget is not null && Kind(widget.Id) is not null)]);
}
