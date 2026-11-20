using System.Text.Json;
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
    public static bool IsRequired(Order order) => Total(order, "grossKg") > LimitKg || Total(order, "valueLei") > LimitLei;

    /// <summary>Suma unui câmp pe linii (doar liniile care îl au), rotunjită la două zecimale.</summary>
    private static double Total(Order order, string field)
    {
        var sum = 0.0;
        foreach (var line in order.Lines.Items())
        {
            if (line.Field(field) is { ValueKind: not JsonValueKind.Undefined } value)
            {
                sum += value.ReadDouble();
            }
        }

        return Rounding.Round(sum, 2);
    }
}
