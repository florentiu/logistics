using Tms.History;
using Tms.Labels;
using Tms.Planning;
using Tms.Routing;
using Tms.Settings;
using Tms.Shared;
using Tms.Shipping;
using Tms.Shipping.Gateway;

namespace Tms.Tests.Support.InMemory;

/// <summary>
/// Nucleul construit doar cu implementări în memorie (fără bază de date și fără framework),
/// pe datele fixe din <see cref="TestData"/>, la 18.11.2026, 17:00. Acțiunile le face mereu
/// același dispecer (<see cref="User"/>), iar istoricul e în <see cref="History"/>. Același
/// obiect dă aceleași comenzi, planuri, setări, expedieri și istoric pentru tot testul.
/// </summary>
public sealed class InMemoryTms
{
    public static Actor User { get; } = new(7, "Ana Test");

    /// <summary>Comenzile; un test le poate înlocui înainte să folosească serviciile (de exemplu cu telefon).</summary>
    public InMemoryOrders Orders { get; set; } = new(TestData.Orders());

    public InMemoryPlans Plans { get; } = new();

    public InMemoryHistory History { get; } = new();

    public InMemorySettings Settings { get; } = new();

    public InMemoryShipments Shipments { get; } = new();

    /// <summary>Integrările transportatorilor (implicit niciuna: AWB de mână).</summary>
    public Gateways Gateways { get; set; } = new();

    public InMemoryLabelOverrides Overrides { get; } = new();

    /// <summary>Adresele aplicației, ca în teste: http://example.com/…</summary>
    public static IUrlGenerator Urls { get; } = new ExampleUrls();

    /// <param name="clock">Implicit oprit la 18.11.2026, 17:00.</param>
    public PlanService Service(TimeProvider? clock = null)
    {
        clock ??= TestClock.At(TestData.Now);

        return new PlanService(
            Orders,
            new InMemoryFleet(TestData.Fleet()),
            new SettingsStore(Settings, clock),
            Plans,
            new EstimatedRoads(),
            clock,
            HistoryOn(clock),
            [Shipping(clock)]); // la confirmare: expedierile (ca modulul Expedieri)
    }

    /// <summary>Expedierile, în <see cref="Shipments"/> (aceleași pentru toată durata testului).</summary>
    public ShippingService Shipping(TimeProvider clock) =>
        new(Shipments, new InMemoryUnitOfWork(), HistoryOn(clock), clock, new FixedUser(User), Gateways, Orders, new SettingsStore(Settings, clock));

    /// <summary>Foile coletelor, pe planul serviciului dat, cu corecturile din <see cref="Overrides"/>.</summary>
    public ParcelLabels Labels(PlanService planning) =>
        new(planning, Orders, new LabelFactory(Urls), Corrections(), new TransportLookup(Plans), HistoryOn(TestClock.At(TestData.Now)));

    /// <summary>Lista coletelor, cu aceleași corecturi ca foile din <see cref="Labels"/>.</summary>
    public ParcelList ParcelList(PlanService planning) => new(planning, Corrections());

    public LabelCorrections Corrections() => new(Overrides, TestClock.At(TestData.Now));

    /// <summary>Istoricul, scris de <see cref="User"/> după ceasul dat.</summary>
    public HistoryLog HistoryOn(TimeProvider clock) => new(History, clock, new FixedUser(User));

    private sealed class ExampleUrls : IUrlGenerator
    {
        public Uri To(string path) => new($"http://example.com/{path}");
    }

    /// <summary>Numerele comenzilor din planul zilei fixe, în ordinea primirii.</summary>
    public static IReadOnlyList<string> WindowNumbers() =>
    [
        .. TestData.Orders()
            .Where(o => o.GetDateTime("received_at") >= new DateTime(2026, 11, 17, 16, 0, 0) && o.GetDateTime("received_at") < new DateTime(2026, 11, 18, 16, 0, 0))
            .OrderBy(o => o.GetDateTime("received_at"))
            .Select(o => o.GetString("number")),
    ];

    /// <summary>Câteva mutări ale dispecerului, ca să trecem și prin drumul „manual” (loadMoves din PHP).</summary>
    public static async Task<IReadOnlyDictionary<string, string>> MoveLikeFixture(PlanService service)
    {
        var numbers = WindowNumbers();
        var moves = new OrderedDictionary<string, string>
        {
            [numbers[0]] = "platforma",
            [numbers[5]] = "vehicle:v2",
            [numbers[10]] = "neplanificat",
            [numbers[15]] = "flota",
        };
        foreach (var (number, target) in moves)
        {
            await service.MoveAsync([number], MoveTarget.Parse(target));
        }

        return moves;
    }
}
