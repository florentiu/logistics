using Logistics.Domain.Geo;
using Logistics.Domain.Shared;

namespace Logistics.Tests.Unit;

/// <summary>
/// Numerele pentru oameni (formatul românesc: punct la mii, virgulă la zecimale) și cheile
/// punctelor din cache-ul de rute.
/// </summary>
public sealed class FormatsTest
{
    public static TheoryData<decimal, string> Quantities => new()
    {
        { 1150m, "1.150" },
        { 2.5m, "2,5" },
        { 2.500m, "2,5" },
        { 0.125m, "0,125" },
        { 1234567.891m, "1.234.567,891" },
        { 0m, "0" },
        { -3.5m, "-3,5" },
    };

    [Theory]
    [MemberData(nameof(Quantities))]
    public void QuantitiesKeepTheirDecimals(decimal quantity, string expected) =>
        Assert.Equal(expected, RomanianFormat.Quantity(quantity));

    [Theory]
    [InlineData(1234.5, 1, "1.234,5")]
    [InlineData(1999.95, 1, "2.000,0")]
    [InlineData(0, 1, "0,0")]
    [InlineData(1234567, 0, "1.234.567")]
    [InlineData(-1234.56, 2, "-1.234,56")]
    public void MeasuresHaveFixedDecimals(double value, int decimals, string expected) =>
        Assert.Equal(expected, RomanianFormat.Number(value, decimals));

    [Theory]
    [InlineData(0, "0")]
    [InlineData(1234567, "1.234.567")]
    public void CountsHaveThousandSeparators(long count, string expected) =>
        Assert.Equal(expected, RomanianFormat.Count(count));

    [Theory]
    [InlineData(44.4268, 26.1025, "44.42680,26.10250")]
    [InlineData(44.123455, 26.000005, "44.12345,26.00001")]
    [InlineData(-0.000004, 1.5, "-0.00000,1.50000")]
    public void APointKeyHasFiveDecimals(double lat, double lng, string expected) =>
        Assert.Equal(expected, new Point(lat, lng).Key);
}
