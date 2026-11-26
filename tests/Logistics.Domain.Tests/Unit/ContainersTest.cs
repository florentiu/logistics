using Logistics.Domain.Containers;
using Logistics.Domain.Geo;
using Logistics.Domain.History;
using Logistics.Domain.Shared;
using Logistics.Tests.Support;
using Logistics.Tests.Support.InMemory;
using Microsoft.Extensions.Time.Testing;
using K = Logistics.Domain.Containers.ContainerEventKind;

namespace Logistics.Tests.Unit;

/// <summary>
/// Urmărirea containerelor, în memorie: codul (ISO 6346), alegerea sursei (ordinea, limita
/// lunară, cheia, sursa care îl ține), drumul calculat din evenimente și cazurile de utilizare.
/// Sursele sunt simulate: aici contează doar ce răspund, nu cum.
/// </summary>
public sealed class ContainersTest
{
    private static readonly Port Mundra = new("INMUN", "Mundra", new Point(22.84, 69.73));
    private static readonly Port Piraeus = new("GRPIR", "Piraeus", new Point(37.94, 23.64));
    private static readonly Port Constanta = new("ROCND", "Constanța", new Point(44.17, 28.65));
    private static readonly Vessel Apus = new("ONE APUS", "9496631");
    private static readonly Vessel Feeder = new("MSC BLACK SEA", null);

    private readonly FakeTimeProvider clock = TestClock.At(new DateTime(2026, 11, 18, 17, 0, 0));
    private readonly InMemoryContainers containers = new();
    private readonly InMemoryContainerSettings settings = new();
    private readonly InMemorySecrets secrets = new();
    private readonly InMemoryHistory history = new();
    private readonly FakeSource traqo = new("traqo", "Traqo");
    private readonly FakeSource shipsgo = new("shipsgo", "ShipsGo");

    // ---------- codul ----------

    [Fact]
    public void ACodeIsWrittenWithoutSpacesAndMustHaveItsCheckDigit()
    {
        Assert.Equal("MRSU6859427", ContainerNumber.Parse(" mrsu 685942-7 ").Value);
        Assert.Equal("CSQU3054383", ContainerNumber.Parse("CSQU3054383").Value); // exemplul din ISO 6346

        Assert.Equal("MRSU6859428: cifra de control nu se potrivește. Verifică codul.", Assert.Throws<InvalidContainerException>(() => ContainerNumber.Parse("MRSU6859428")).Message);
        Assert.Equal("„MRSU685942” nu e un cod de container: 4 litere și 7 cifre, de pildă MSKU1234565.", Assert.Throws<InvalidContainerException>(() => ContainerNumber.Parse("MRSU685942")).Message);
        Assert.Throws<InvalidContainerException>(() => ContainerNumber.Parse("MRSX6859427")); // a patra literă e U, J sau Z
        Assert.Throws<InvalidContainerException>(() => ContainerNumber.Parse(null));
    }

    // ---------- alegerea sursei ----------

    [Fact]
    public async Task ANewContainerTriesTheSourcesInOrderAndTheFirstThatHasItTakesIt()
    {
        await Choose(("traqo", null), ("shipsgo", null));
        traqo.Answers(new SourceAnswer(SourceResult.NotFound, "Traqo nu-l găsește."));
        shipsgo.Answers(SourceAnswer.Found(Track()));

        var added = await Service().AddAsync("MRSU6859427");

        Assert.Equal(("shipsgo", Now, SourceResult.Found, ""), (added.Source, added.SourceSince, added.LastResult, added.Problem));
        Assert.Equal(1, (traqo.Calls, shipsgo.Calls).Item1);
        Assert.Equal(("MAEU", "INMUN", "ROCND"), (added.Line!.Code, added.Origin!.Code, added.Destination!.Code));
        Assert.Equal(4, (await containers.EventsAsync([added.Id!.Value]))[added.Id.Value].Count);
    }

    [Fact]
    public async Task AContainerStaysWithItsSourceEvenIfAnotherComesFirstNow()
    {
        await Choose(("shipsgo", null));
        shipsgo.Answers(SourceAnswer.Found(Track()));
        var added = await Service().AddAsync("MRSU6859427");

        await Choose(("traqo", null), ("shipsgo", null)); // Traqo pusă prima după
        traqo.Answers(SourceAnswer.Found(Track()));
        var refreshed = await Service().RefreshAsync("MRSU6859427");

        Assert.Equal((0, 2), (traqo.Calls, shipsgo.Calls));
        Assert.Equal(("shipsgo", added.SourceSince), (refreshed.Source, refreshed.SourceSince));
    }

    [Fact]
    public async Task WhenItsSourceLosesTheKeyTheNextSourceTakesIt()
    {
        await Choose(("traqo", null), ("shipsgo", null));
        traqo.Answers(SourceAnswer.Found(Track()));
        await Service().AddAsync("MRSU6859427");

        clock.Advance(TimeSpan.FromHours(2));
        traqo.Answers(new SourceAnswer(SourceResult.NoAccess, "Traqo: cheia API nu e primită."));
        shipsgo.Answers(SourceAnswer.Found(Track()));
        var moved = await Service().RefreshAsync("MRSU6859427");

        Assert.Equal(("shipsgo", Now), (moved.Source, moved.SourceSince)); // de acum se numără la ShipsGo
    }

    [Fact]
    public async Task AMonthlyLimitSkipsTheSourceUntilTheNextMonth()
    {
        await Choose(("traqo", 1), ("shipsgo", null));
        traqo.Answers(SourceAnswer.Found(Track()));
        shipsgo.Answers(SourceAnswer.Found(Track()));

        Assert.Equal("traqo", (await Service().AddAsync("MRSU6859427")).Source);
        Assert.Equal("shipsgo", (await Service().AddAsync("CSQU3054383")).Source); // Traqo a luat unul luna asta

        clock.MoveTo(new DateTime(2026, 12, 1, 0, 0, 0)); // luna nouă, ora României
        Assert.Equal("traqo", (await Service().AddAsync("MSKU1234565")).Source);
        Assert.Equal(2, traqo.Calls);
    }

    [Fact]
    public async Task WhenNoSourceTakesItTheContainerSaysWhy()
    {
        var none = await Service().AddAsync("MRSU6859427");
        Assert.Equal((SourceResult.NoAccess, "Nicio sursă aleasă: Containere → Surse.", (string?)null), (none.LastResult, none.Problem, none.Source));

        await Choose(("traqo", null), ("shipsgo", null));
        traqo.Answers(new SourceAnswer(SourceResult.LimitReached, "Traqo: s-a terminat cota."));
        shipsgo.Answers(new SourceAnswer(SourceResult.NotFound, "ShipsGo nu-l găsește."));
        var missing = await Service().RefreshAsync("MRSU6859427");
        Assert.Equal((SourceResult.NotFound, "Traqo: s-a terminat cota. ShipsGo nu-l găsește."), (missing.LastResult, missing.Problem));
    }

    [Fact]
    public async Task ASourceThatIsDownIsAskedAgainLaterInsteadOfSpendingAnotherQuota()
    {
        await Choose(("traqo", null), ("shipsgo", null));
        traqo.Answers(new SourceAnswer(SourceResult.Unavailable, "Traqo nu răspunde.", AskAgainAt: Now.AddMinutes(5)));

        var waiting = await Service().AddAsync("MRSU6859427");

        Assert.Equal((0, (string?)null, Now.AddMinutes(5)), (shipsgo.Calls, waiting.Source, waiting.AskAgainAt));
    }

    // ---------- urmărirea periodică ----------

    [Fact]
    public async Task OnlyContainersThatAreDueAreAskedAgain()
    {
        await Choose(("traqo", null));
        traqo.Answers(SourceAnswer.Found(Track(), askAgainAt: Now.AddHours(12)));
        await Service().AddAsync("MRSU6859427");
        traqo.Answers(SourceAnswer.Found(Track(delivered: true)));
        await Service().AddAsync("CSQU3054383"); // a ieșit din terminalul de destinație
        traqo.Answers(SourceAnswer.Found(Track()));
        await Service().AddAsync("MSKU1234565");
        await Service().StopAsync("MSKU1234565");
        traqo.Reset();

        Assert.Equal(0, await Service().TrackDueAsync()); // primul cere 12 ore, al doilea e livrat, al treilea e oprit
        clock.Advance(TimeSpan.FromHours(12));
        Assert.Equal(1, await Service().TrackDueAsync());
        Assert.Equal(1, traqo.Calls);
    }

    [Fact]
    public async Task AddingTheSameContainerAgainDoesNotAskAgainAndAStoppedOneComesBack()
    {
        await Choose(("traqo", null));
        traqo.Answers(SourceAnswer.Found(Track()));
        var first = await Service().AddAsync("MRSU6859427");

        Assert.Equal(first, await Service().AddAsync("mrsu6859427"));
        Assert.Equal(1, traqo.Calls);

        await Service().StopAsync("MRSU6859427");
        Assert.True((await Service().AddAsync("MRSU6859427")).Active);
        Assert.Equal(2, traqo.Calls);
        Assert.Equal(
            [HistoryAction.ContainerAdded, HistoryAction.ContainerStopped, HistoryAction.ContainerAdded],
            history.All.Where(e => e.Subject == "MRSU6859427").Select(e => e.Action));
        Assert.Equal("Ana Test", history.All[0].Actor.Name);
        await Assert.ThrowsAsync<ContainerNotFoundException>(() => Service().RefreshAsync("CSQU3054383"));
    }

    // ---------- sursele ----------

    [Fact]
    public async Task TheSourcesAreSavedInOrderWithTheirKeysAndLimits()
    {
        await Service().SaveSourcesAsync([new("shipsgo", 3), new("traqo", null)], new Dictionary<string, string> { ["traqo"] = " cheie-traqo " });

        Assert.Equal("cheie-traqo", await secrets.GetAsync("containers.traqo.apiKey"));
        var states = await Service().SourcesAsync();
        Assert.Equal(
            [("shipsgo", 1, (int?)3, false), ("traqo", 2, null, true)],
            states.Select(s => (s.Source.Key, s.Position!.Value, s.MonthlyLimit, s.HasKey)));
        Assert.Equal("ShipsGo (3/lună), Traqo", history.All.Single(e => e.Action == HistoryAction.ContainerSourcesChanged).Description());

        await Assert.ThrowsAsync<InvalidContainerException>(() => Service().SaveSourcesAsync([new("vizion", null)], new Dictionary<string, string>()));
        await Assert.ThrowsAsync<InvalidContainerException>(() => Service().SaveSourcesAsync([new("traqo", null), new("traqo", 2)], new Dictionary<string, string>()));
        await Assert.ThrowsAsync<InvalidContainerException>(() => Service().SaveSourcesAsync([new("traqo", 0)], new Dictionary<string, string>()));
    }

    // ---------- drumul ----------

    [Fact]
    public void TheJourneyIsReadOnlyFromTheEventsWhateverTheSource()
    {
        var container = TrackedContainer.New(ContainerNumber.Parse("MRSU6859427"), "Ana", Now) with { Destination = Constanta, Eta = Now.AddDays(3) };

        var atSea = ContainerJourney.Of(container, Events().Take(3).ToList(), Now);
        Assert.Equal((ContainerStatus.AtSea, "Pe mare cu ONE APUS, plecat din Mundra", Apus), (atSea.Status, atSea.Text, atSea.Vessel));
        Assert.Equal(["Mundra"], atSea.Stops.Select(s => s.Port!.Name));

        var transshipment = ContainerJourney.Of(container, [.. Events().Take(3), Event(K.Arrived, -5, Piraeus, Apus), Event(K.Discharged, -4, Piraeus, null)], Now);
        Assert.Equal((ContainerStatus.Transshipment, "Descărcat în Piraeus", (Vessel?)null), (transshipment.Status, transshipment.Text, transshipment.Vessel));

        var feeder = ContainerJourney.Of(container, [.. transshipment.Stops.SelectMany(s => s.Events), Event(K.Loaded, -2, Piraeus, Feeder), Event(K.Arrived, 3, Constanta, Feeder, actual: false)], Now);
        Assert.Equal((ContainerStatus.Transshipment, Feeder), (feeder.Status, feeder.Vessel));
        Assert.Equal(["Mundra", "Piraeus", "Constanța"], feeder.Stops.Select(s => s.Port!.Name)); // și ce e doar estimat

        var arrived = ContainerJourney.Of(container, [.. Events(), Event(K.Discharged, 1, Constanta, null), Event(K.GateOut, 2, Constanta, null)], Now.AddDays(5));
        Assert.Equal((ContainerStatus.Delivered, "Ieșit din terminal, Constanța", false), (arrived.Status, arrived.Text, arrived.EtaPassed));

        Assert.True(ContainerJourney.Of(container, Events().Take(3).ToList(), Now.AddDays(4)).EtaPassed); // ETA trecut, nava pe drum
        Assert.Equal((ContainerStatus.Unknown, "Fără evenimente încă"), (ContainerJourney.Of(container, [], Now).Status, ContainerJourney.Of(container, [], Now).Text));
    }

    // ---------- harta ----------

    [Fact]
    public void AtSeaThePositionIsWhereTheTimeSinceDepartureSaysOnTheRouteToTheNextPort()
    {
        var container = OnMap() with { Eta = Now.AddDays(3) };
        // plecat din Piraeus acum o zi, sosește la Constanța peste 3 zile: un sfert din drum
        List<ContainerEvent> events =
        [
            .. Events().Take(3).Select(Located),
            Located(Event(K.Arrived, -5, Piraeus, Apus)),
            Located(Event(K.Discharged, -4, Piraeus, null)),
            Located(Event(K.Loaded, -2, Piraeus, Feeder)),
            Located(Event(K.Departed, -1, Piraeus, Feeder)),
            Located(Event(K.Arrived, 3, Constanta, Feeder, actual: false)),
        ];

        var trace = Trace(container, events);

        Assert.True(trace.AtSea);
        Assert.Equal(["INMUN", "GRPIR", "ROCND"], trace.Places.Select(p => p.Code));
        var piraeus = Piraeus.Location!;
        var constanta = Constanta.Location!;
        Assert.Equal(piraeus.Lat + ((constanta.Lat - piraeus.Lat) * 0.25), trace.Position!.Lat, 1);
        Assert.Equal(piraeus.Lng + ((constanta.Lng - piraeus.Lng) * 0.25), trace.Position.Lng, 1);
        Assert.Equal((Mundra.Location, trace.Position), (trace.Traveled[0], trace.Traveled[^1])); // de la plecare până acum
        Assert.Equal((trace.Position, constanta), (trace.Remaining[0], trace.Remaining[^1])); // de acum până la Constanța
    }

    [Fact]
    public void InPortThePositionIsThePortAndTheDestinationEndsTheRouteEvenWithoutEvents()
    {
        var container = OnMap() with { Destination = Constanta };

        var transshipment = Trace(container, [.. Events().Take(3).Select(Located), Located(Event(K.Discharged, -4, Piraeus, null))]);
        Assert.Equal((false, Piraeus.Location), (transshipment.AtSea, transshipment.Position));
        Assert.Equal(["INMUN", "GRPIR", "ROCND"], transshipment.Places.Select(p => p.Code)); // Constanța din destinație
        Assert.Equal((Mundra.Location, Piraeus.Location), (transshipment.Traveled[0], transshipment.Traveled[^1]));

        var waiting = Trace(container, [Located(Event(K.GateIn, 1, Mundra, null, actual: false))]);
        Assert.Equal((false, Mundra.Location, 0), (waiting.AtSea, waiting.Position, waiting.Traveled.Count)); // n-a plecat

        var delivered = Trace(container, [.. Events().Take(3).Select(Located), Located(Event(K.GateOut, 1, Constanta, null))]);
        Assert.Equal((Constanta.Location, 0), (delivered.Position, delivered.Remaining.Count));

        var nowhere = Events().Select(e => e with { Port = e.Port! with { Location = null } }).ToList();
        Assert.Equal(ContainerTrace.None, Trace(container with { Destination = new Port("ROCND", "Constanța") }, nowhere)); // fără loc pe hartă, nimic
    }

    private DateTimeOffset Now => clock.GetLocalNow();

    private ContainerTrace Trace(TrackedContainer container, List<ContainerEvent> events) =>
        ContainerTrace.Of(container, ContainerJourney.Of(container, events, Now), new StraightRoutes(), Now);

    private TrackedContainer OnMap() => TrackedContainer.New(ContainerNumber.Parse("MRSU6859427"), "Ana", Now) with { Destination = Constanta };

    // portul evenimentului, cu locul lui pe hartă
    private static ContainerEvent Located(ContainerEvent item) =>
        item with { Port = new[] { Mundra, Piraeus, Constanta }.First(port => port.IsSameAs(item.Port)) };

    /// <summary>Drumul pe mare simulat: linia dreaptă dintre porturi.</summary>
    private sealed class StraightRoutes : ISeaRoutes
    {
        public IReadOnlyList<Point> Between(Point from, Point to) => [from, to];
    }

    private ContainerService Service() => new(
        containers,
        new ContainerSources([traqo, shipsgo], settings, containers, clock),
        settings,
        secrets,
        new InMemoryUnitOfWork(),
        new HistoryLog(history, clock, new FixedUser(new Actor(7, "Ana Test"))),
        clock,
        new FixedUser(new Actor(7, "Ana Test")));

    private Task Choose(params (string Source, int? Limit)[] sources) =>
        settings.SaveAsync(new ContainerSettings([.. sources.Select(s => new SourceChoice(s.Source, s.Limit))]));

    /// <summary>Mundra → Constanța cu ONE APUS: intrat, încărcat, plecat, cu sosirea estimată la Constanța.</summary>
    private ContainerTrack Track(bool delivered = false) => new(
        new ShippingLine("MAEU", "Maersk"),
        Mundra,
        Constanta,
        Now.AddDays(3),
        null,
        delivered ? [.. Events(), Event(K.GateOut, 1, Constanta, null)] : Events());

    private List<ContainerEvent> Events() =>
    [
        Event(K.GateIn, -10, Mundra, null),
        Event(K.Loaded, -9, Mundra, Apus),
        Event(K.Departed, -8, Mundra, Apus),
        Event(K.Arrived, 3, Constanta, Apus, actual: false),
    ];

    private ContainerEvent Event(K kind, int days, Port port, Vessel? vessel, bool actual = true) =>
        new(Now.AddDays(days), kind, actual, port, vessel, vessel is null ? null : "612W", kind.ToString());

    /// <summary>O sursă simulată: răspunde ce i se spune și numără întrebările.</summary>
    private sealed class FakeSource(string key, string name) : IContainerSource
    {
        private SourceAnswer answer = new(SourceResult.NotFound, $"{name} nu-l găsește.");

        public string Key => key;

        public string Name => name;

        public int Calls { get; private set; }

        public void Answers(SourceAnswer next) => answer = next;

        public void Reset() => Calls = 0;

        public Task<SourceAnswer> TrackAsync(ContainerNumber number, CancellationToken cancellationToken = default)
        {
            Calls++;

            return Task.FromResult(answer);
        }
    }
}
