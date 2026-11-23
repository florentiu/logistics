using Logistics.Domain.Orders;

namespace Logistics.Domain.Labels;

/// <summary>
/// Când o partidă cere cod UIT (RO e-Transport, ANAF): peste 500 kg brut sau peste 10.000 lei
/// fără TVA, însumate pe liniile comenzii. Pe foaie e căsuța „UIT necesar”, doar la flota
/// proprie. Declarațiile e-Transport (XML-ul) nu fac parte din produs.
/// </summary>
public static class UitRequirement
{
    public const decimal LimitKg = 500;

    public const decimal LimitLei = 10000;

    /// <summary>Partida trece de prag, deci se declară.</summary>
    public static bool IsRequired(Order order) =>
        Total(order, line => line.GrossKg) > LimitKg || Total(order, line => line.ValueLei) > LimitLei;

    /// <summary>Suma unui câmp pe linii (doar liniile care îl au).</summary>
    private static decimal Total(Order order, Func<OrderLine, decimal?> field) => order.Lines.Sum(line => field(line) ?? 0);
}
