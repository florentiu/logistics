using Logistics.Domain.LoadPlans;

namespace Logistics.Tests.Unit;

/// <summary>
/// Spațiile standard ale simulărilor de încărcare: fiecare se găsește după cheie, ușa nu e mai mare
/// decât interiorul, iar sarcina utilă e cea din surse (sau lipsește, unde sursele nu o dau).
/// </summary>
public sealed class CargoSpacesTest
{
    [Fact]
    public void EachSpaceIsFoundByItsKeyAndHasItsOwnName()
    {
        Assert.All(CargoSpaces.All, space => Assert.Same(space, CargoSpaces.Find(space.Key)));
        Assert.Equal(CargoSpaces.All.Count, CargoSpaces.All.Select(space => space.Name).Distinct().Count());
        Assert.Null(CargoSpaces.Find("53hc"));
        Assert.Null(CargoSpaces.Find(null));
    }

    [Fact]
    public void TheDoorIsNoLargerThanTheInterior()
    {
        Assert.All(CargoSpaces.All.Where(space => space.Door is not null), space =>
        {
            Assert.InRange(space.Door!.Width, 1, space.Width);
            Assert.InRange(space.Door.Height, 1, space.Height);
        });
    }

    [Fact]
    public void ThePayloadIsTheRatingMinusTheTareWhereTheSourcesGiveBoth()
    {
        // exemplul din MSC.1/Circ.1498, 2.1.1: 30.480 kg brut, 4.000 kg tara, 26.480 kg sarcina utilă
        Assert.Equal(26_480, CargoSpaces.Find("40dv")!.Payload);
        Assert.Equal(26_480, CargoSpaces.Find("40hc")!.Payload);

        // 40 t pe drum, minus tractorul (8,2 t) și remorca din fișă (7,1 t)
        Assert.Equal(24_700, CargoSpaces.Find("curtainsider")!.Payload);

        // tara reefer-ului nu e în surse: sarcina utilă se scrie în simulare
        Assert.Null(CargoSpaces.Find("20rf")!.Payload);
        Assert.Null(CargoSpaces.Find("reefer-trailer")!.Payload);
    }
}
