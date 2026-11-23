namespace Logistics.Kernel.Geo;

/// <summary>O localitate: județul (indicativul), zona de livrare și coordonatele ei.</summary>
public sealed record City(string Name, string County, string Zone, double Lat, double Lng)
{
    public Point Point => new(Lat, Lng);
}
