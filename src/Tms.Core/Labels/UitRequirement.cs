using Tms.Orders;
using Tms.Shared;

namespace Tms.Labels;

/// <summary>
/// Când o partidă cere cod UIT (RO e-Transport, ANAF): peste 500 kg brut sau peste 10.000 lei
/// fără TVA, însumate pe liniile comenzii. Pe foaie e căsuța „UIT necesar”, doar la flota
/// proprie. Declarațiile e-Transport (XML-ul) nu fac parte din produs.
/// </summary>
public static class UitRequirement
{
    public const double LimitKg = 500;

    public const double LimitLei = 10000;

    /// <summary>Partida trece de prag, deci se declară.</summary>
    public static bool IsRequired(Order order) =>
        Total(order, line => line.GrossKg) > LimitKg || Total(order, line => line.ValueLei) > LimitLei;

    /// <summary>Suma unui câmp pe linii (doar liniile care îl au), rotunjită la două zecimale.</summary>
    private static double Total(Order order, Func<OrderLine, double?> field) =>
        Rounding.Round(order.Lines.Sum(line => field(line) ?? 0), 2);
}
