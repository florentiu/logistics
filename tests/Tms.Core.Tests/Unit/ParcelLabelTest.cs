using System.Text.Json.Nodes;
using Tms.Labels;
using Tms.Shared;
using Tms.Transport;
using static Tms.Tests.Support.TestOrders;

namespace Tms.Tests.Unit;

/// <summary>Foaia unui colet: corecturile, nivelurile lor și ce scrie la transport.</summary>
public sealed class ParcelLabelTest
{
    [Fact]
    public void FormTrimsAndChecksEachField()
    {
        var form = CorrectionForm.Submit(new JsonObject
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
            [("date", "Alege o dată."), ("transport.stop", "Trebuie să fie un număr întreg."), ("content.qty", "Trebuie să fie un număr.")],
            form.Errors.Select(e => (e.Key, e.Value)));
        Assert.Equal("Client Corectat", form.Values["recipient.name"]);
        Assert.Equal("9,5", form.Values["content.kg"]);
        Assert.Equal(150, Texts.Length(form.Values["notes"]));
        Assert.False(form.Values.ContainsKey("necunoscut"));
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
            var corrected = label.With(Values((field.Value, "scris de mână")));

            Assert.Equal("scris de mână", corrected.Get(field));
            Assert.Equal([field.Value], corrected.Edited);
        }
        // foaia de la care am plecat a rămas cum era
        Assert.Equal(("", (LabelValue?)null, 0), (label.Notes, label.Transport.Stop, label.Edited.Count));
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
            "2026-11-19");
    }

    private static Dictionary<string, string> Values(params (string Key, string Value)[] values) => values.ToDictionary(v => v.Key, v => v.Value);
}
