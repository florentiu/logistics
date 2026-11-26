using Logistics.Domain.Geo;

namespace Logistics.Domain.Containers;

/// <summary>
/// Drumul pe mare între două porturi, pe rețeaua maritimă (prin strâmtori și canale, nu peste
/// uscat): pentru desenul de pe hartă, nu pentru navigație. Implementarea e în infrastructură.
/// </summary>
public interface ISeaRoutes
{
    /// <summary>Punctele drumului, de la <paramref name="from"/> la <paramref name="to"/> (amândouă incluse).</summary>
    IReadOnlyList<Point> Between(Point from, Point to);
}
