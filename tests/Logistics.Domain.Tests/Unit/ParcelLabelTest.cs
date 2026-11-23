using Logistics.Domain.Labels;
using Logistics.Domain.Settings.Transport;
using static Logistics.Tests.Support.TestOrders;

namespace Logistics.Tests.Unit;

/// <summary>Foaia unui colet: corecturile, nivelurile lor și ce scrie la transport.</summary>
public sealed class ParcelLabelTest
{
    [Fact]
    public void FormTrimsAndChecksEachField()
    {
        var form = CorrectionForm.Submit(new Dictionary<string, string>
        {
            ["recipient.name"] = "  Client Corectat  ",
            ["date"] = "mâine",
            ["transport.stop"] = "2a",
            ["content.qty"] = "-1",
            ["content.kg"] = "9,5",
            ["notes"] = new string('a', 200),
            ["necunoscut"] = "x",
        });

        Assert.False(form.IsValid);
        Assert.Equal(
            [("date", "Alege o dată."), ("transport.stop", "Trebuie să fie un număr întreg."), ("content.qty", "Trebuie să fie un număr."), ("notes", "Cel mult 150 de caractere.")],
            form.Errors.Select(e => (e.Key, e.Value)).OrderBy(e => e.Key == "notes"));
        Assert.Equal("Client Corectat", form.Values["recipient.name"]);
        Assert.Equal("9,5", form.Values["content.kg"]);
        Assert.False(form.Values.ContainsKey("necunoscut"));
        Assert.False(form.Values.ContainsKey("date")); // cele greșite rămân doar în Errors
    }

    [Fact]
    public void GoodValuesAreAlwaysWrittenTheSameWay()
    {
        var form = CorrectionForm.Submit(new Dictionary<string, string>
        {
            ["content.kg"] = "9.50",
            ["content.qty"] = "1200",
            ["transport.stop"] = "007",
        });

        Assert.True(form.IsValid);
        Assert.Equal([("content.qty", "1200"), ("content.kg", "9,5"), ("transport.stop", "7")], form.Values.Select(v => (v.Key, v.Value)).OrderBy(v => v.Key == "transport.stop"));
        var label = Label().With(form.Values);
        Assert.Equal(((decimal?)9.5m, (decimal?)1200, (int?)7), (label.Content.Kg, label.Content.Qty, label.Transport.Stop));
    }

    [Fact]
    public void TheSameValuesMarkNothingAsCorrected()
    {
        var label = Label();

        // ce trimite previzualizarea pentru un formular neatins: toate câmpurile, cu textul de acum (și cele goale)
        var same = label.With(Enum.GetValues<LabelField>().Select(f => KeyValuePair.Create(f.Value, label.Get(f))));

        Assert.Empty(same.Edited);
    }

    [Fact]
    public void CorrectionMarksOnlyWhatChangedAndKeepsTheOriginal()
    {
        var label = Label();
        var edited = label.With(Values(("recipient.name", "Client A"), ("notes", "Fragil"), ("necunoscut", "x")));

        Assert.Equal(["notes"], edited.Edited); // destinatarul era deja „Client A”
        Assert.Equal("Fragil", edited.Get(LabelField.Notes));
        Assert.Equal("", label.Get(LabelField.Notes)); // foaia de la care am plecat nu se schimbă
    }

    [Fact]
    public void EveryCorrectableFieldIsOnTheSheet()
    {
        var label = Label();

        foreach (var field in Enum.GetValues<LabelField>())
        {
            // o valoare bună pentru tipul câmpului
            var value = field switch
            {
                LabelField.Date => "2026-11-21",
                LabelField.TransportStop => "7",
                LabelField.ContentQty => "2,5",
                LabelField.ContentKg => "9,5",
                _ => "scris de mână",
            };
            var corrected = label.With(Values((field.Value, value)));

            Assert.Equal(value, corrected.Get(field));
            Assert.Equal([field.Value], corrected.Edited);
        }
        // foaia de la care am plecat a rămas cum era
        Assert.Equal(("", (int?)null, 0), (label.Notes, label.Transport.Stop, label.Edited.Count));
    }

    [Fact]
    public void OrderFieldsApplyToTheWholeOrderParcelFieldsToOneParcel()
    {
        var label = Label();

        Assert.Equal(LabelLevel.Comanda, LabelField.RecipientName.Level);
        Assert.Equal(LabelLevel.Colet, LabelField.Notes.Level);
        Assert.Equal("A", LabelLevel.Comanda.KeyFor(label));
        Assert.Equal("A-01", LabelLevel.Colet.KeyFor(label));
    }

    [Fact]
    public void TransportSaysHowTheParcelLeaves()
    {
        OrderTransport[] transports =
        [
            OrderTransport.By(Method.Flota, ""),
            OrderTransport.ByCarrier(new Carrier("curier", "Curier", 16), ""),
            OrderTransport.By(Method.Neplanificat, ""),
            OrderTransport.Tomorrow("16:00"),
            OrderTransport.Unknown(),
        ];

        Assert.Equal(["Mașina proprie", "Curier", "De planificat", "Planul de mâine", "—"], transports.Select(t => new LabelTransport(t).Label));
    }

    private static ParcelLabel Label()
    {
        var order = Order("A", "Brașov");

        return ParcelLabel.Sheet(
            order,
            order.Packages[0],
            1,
            "http://example.com/labels/parcel/A/1",
            "<svg/>",
            new LabelTransport(OrderTransport.ByCarrier(new Carrier("curier", "Curier", 16), "")),
            new Sender("Firma Test SRL", null, "Str. Depozitului 7", "București", "București"),
            new DateOnly(2026, 11, 19));
    }

    private static Dictionary<string, string> Values(params (string Key, string Value)[] values) => values.ToDictionary(v => v.Key, v => v.Value);
}
