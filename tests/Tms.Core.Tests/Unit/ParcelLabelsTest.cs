using System.Text.Json.Nodes;
using Tms.Labels;
using Tms.Tests.Support.InMemory;

namespace Tms.Tests.Unit;

/// <summary>
/// Foile pentru colete din nucleu. (În PHP, SameTripLabelsAsThroughTheDatabase compara foile din
/// memorie cu cele din bază; în .NET nucleul se testează tot în memorie, deci verificarea aceea
/// e <c>LabelsAndETransportCharacterizationTest.LabelsForTrip</c>.)
/// </summary>
public sealed class ParcelLabelsTest
{
    private const string Day = "2026-11-19";

    private readonly InMemoryTms tms = new();

    [Fact]
    public async Task CorrectionsStayOnTheirLevel()
    {
        var service = tms.Service();
        var labels = tms.Labels(service);
        var order = (await service.PlanAsync()).Plan.Orders.First(o => o.Order.Parcels >= 2).Order.Number;

        await labels.SaveAsync(order, 2, Day, Values(("recipient.name", "Client Corectat"), ("notes", "Fragil")));
        var sheets = (await labels.ForOrderAsync(order, Day))!;

        Assert.Equal([order, $"{order}-02"], await labels.EditedKeysAsync());
        Assert.Equal("Client Corectat", sheets[0].Get(LabelField.RecipientName)); // nivel „comandă”: toate coletele
        Assert.Equal("", sheets[0].Get(LabelField.Notes));                          // nivel „colet”: doar coletul 2
        Assert.Equal("Fragil", sheets[1].Get(LabelField.Notes));

        await labels.ResetAsync(order, 2, Day);
        Assert.Empty(await labels.EditedKeysAsync());
    }

    [Fact]
    public async Task OrderOnATripGetsItsVanAndStop()
    {
        var service = tms.Service();
        var trip = (await service.PlanAsync()).Plan.Trip("v1")!;
        var stop = trip.Stops[2];

        var block = (await tms.Labels(service).ForOrderAsync(stop.Order.Number, Day))![0].Transport;

        Assert.Equal(("flota", "Mașina proprie"), (block.Transport.Key, block.Label));
        Assert.Equal((trip.Vehicle.Plate, trip.Destination, "3", (int?)trip.Stops.Count), (block.Plate, block.Destination, block.Stop?.ToString(), block.Stops));
    }

    [Fact]
    public async Task OrderThatCameAfterTheCutoffSaysTomorrow()
    {
        var service = tms.Service();
        var late = (await service.PlanAsync()).Tomorrow[0];

        var block = (await tms.Labels(service).ForOrderAsync(late.Number, Day))![0].Transport;

        Assert.Equal(("maine", "Planul de mâine", (string?)null, (LabelValue?)null), (block.Transport.Key, block.Label, block.Plate, block.Stop));
    }

    [Fact]
    public async Task UnknownOrderOrVanHasNoSheets()
    {
        var labels = tms.Labels(tms.Service());

        Assert.Null(await labels.ForOrderAsync("CMD-99999", Day));
        Assert.Null(await labels.FieldsAsync("CMD-99999", 1, Day));
        Assert.Null(await labels.PreviewAsync("CMD-99999", 1, Day, new JsonObject { ["notes"] = "x" }));
        Assert.Null(await labels.ForTripAsync("v9", Day));
    }

    [Fact]
    public async Task TripSheetsFollowTheStops()
    {
        var service = tms.Service();
        var trip = (await service.PlanAsync()).Plan.Trip("v1")!;

        var sheets = (await tms.Labels(service).ForTripAsync("v1", Day))!.Labels;

        Assert.Equal(trip.Stops.Select(s => s.Order.Number), sheets.Select(s => s.Order).Distinct());
        Assert.Equal(trip.Stops.Sum(s => s.Order.Parcels), sheets.Count);
    }

    [Fact]
    public async Task PreviewShowsTheCorrectionButDoesNotSaveIt()
    {
        var service = tms.Service();
        var labels = tms.Labels(service);
        var order = (await service.PlanAsync()).Plan.Orders[0].Order.Number;

        var preview = (await labels.PreviewAsync(order, 1, Day, new JsonObject { ["notes"] = "Doar privit" }))!;

        Assert.Equal(("Doar privit", "notes"), (preview.Notes, Assert.Single(preview.Edited)));
        Assert.Equal("", (await labels.ForOrderAsync(order, Day))![0].Notes);
        Assert.Empty(await labels.EditedKeysAsync());
    }

    [Fact]
    public async Task WritingBackTheAutomaticValueRemovesTheCorrection()
    {
        var service = tms.Service();
        var labels = tms.Labels(service);
        var order = (await service.PlanAsync()).Plan.Orders[0].Order;

        await labels.SaveAsync(order.Number, 1, Day, Values(("notes", "Fragil"), ("recipient.name", order.Client)));
        Assert.Equal([$"{order.Number}-01"], await labels.EditedKeysAsync()); // destinatarul era deja acela

        await labels.SaveAsync(order.Number, 1, Day, Values(("notes", "")));
        Assert.Empty(await labels.EditedKeysAsync());
    }

    [Fact]
    public async Task FieldsShowWhatIsPrintedNextToWhatWasAutomatic()
    {
        var service = tms.Service();
        var labels = tms.Labels(service);
        var order = (await service.PlanAsync()).Plan.Orders[0].Order;
        await labels.SaveAsync(order.Number, 1, Day, Values(("recipient.name", "Client Corectat")));

        var fields = (await labels.FieldsAsync(order.Number, 1, Day))!.Fields.ToDictionary(f => f.Key);

        Assert.Equal(("comanda", "Client Corectat", order.Client), (fields["recipient.name"].Level, fields["recipient.name"].Value, fields["recipient.name"].Auto));
        Assert.Equal(("colet", "", ""), (fields["notes"].Level, fields["notes"].Value, fields["notes"].Auto));
    }

    [Fact]
    public async Task ParcelListHasTripsFirstThenCouriersThenUnplanned()
    {
        var service = tms.Service();
        var plan = (await service.PlanAsync()).Plan;

        var groups = await tms.ParcelList(service).GroupsAsync();

        var trips = plan.Trips.Where(t => !t.IsEmpty).Select(t => $"vehicle:{t.Vehicle.Id}");
        var lanes = ((string[])["platforma", "curier", "neplanificat"]).Where(lane => plan.OrdersIn(lane).Count > 0); // transportatorii, apoi neplanificatele
        Assert.Equal([.. trips, .. lanes], groups.Select(g => g.Id));
        Assert.Equal(plan.Orders.Count, groups.Sum(g => g.Orders.Count)); // fiecare comandă o dată
    }

    [Fact]
    public async Task ParcelListMarksWhatWasCorrected()
    {
        var service = tms.Service();
        var labels = tms.Labels(service);
        var order = (await service.PlanAsync()).Plan.Orders.First(o => o.Order.Parcels >= 3).Order.Number;
        async Task<List<bool>> Edited() =>
            [.. (await tms.ParcelList(service).GroupsAsync()).SelectMany(g => g.Orders).First(o => o.Id == order).Parcels.Select(p => p.Edited)];

        await labels.SaveAsync(order, 2, Day, Values(("notes", "Fragil")));                 // doar coletul 2
        Assert.Equal([false, true, false], (await Edited()).Take(3));

        await labels.SaveAsync(order, 1, Day, Values(("recipient.name", "Alt client"))); // toată comanda
        Assert.DoesNotContain(false, await Edited());
    }

    private static Dictionary<string, string> Values(params (string Key, string Value)[] values) => values.ToDictionary(v => v.Key, v => v.Value);
}
