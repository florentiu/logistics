using Tms.Geo;
using Tms.Shared;

namespace Tms.Tests.Unit;

/// <summary>
/// Cantitățile și cheile punctelor se scriu exact ca în aplicația PHP (number_format și
/// sprintf), pentru că apar pe pagini, pe foi și în cache-ul de rute. Valorile așteptate
/// sunt luate din PHP 8.4.
/// </summary>
public sealed class FormatsTest
{
    [Theory]
    [InlineData(1150, "1.150")]
    [InlineData(2.5, "2,50")]
    [InlineData(2.675, "2,68")]
    [InlineData(0.285, "0,29")]
    [InlineData(1.005, "1,01")]
    [InlineData(1234567.891, "1.234.567,89")]
    [InlineData(0, "0")]
    [InlineData(-3.5, "-3,50")]
    [InlineData(1e-9, "0,00")]
    public void QuantitiesAreWrittenForPeople(double quantity, string expected) =>
        Assert.Equal(expected, Quantity.Format(quantity));

    [Theory]
    [InlineData(44.4268, 26.1025, "44.42680,26.10250")]
    [InlineData(44.123455, 26.000005, "44.12345,26.00001")]
    [InlineData(-0.000004, 1.5, "-0.00000,1.50000")]
    public void APointKeyHasFiveDecimals(double lat, double lng, string expected) =>
        Assert.Equal(expected, new Point(lat, lng).Key);
}
