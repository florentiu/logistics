using System.Globalization;
using Tms.Shared;

namespace Tms.Warehouse;

/// <summary>
/// Un loc din depozit. Rafturile au codul rândului, al coloanei și al nivelului („B-04-2” =
/// rândul B, coloana 4, nivelul 2). Două zone nu sunt rafturi: recepția (RECEPTIE), unde
/// ajunge marfa recepționată până se depozitează, și expedierea (EXPEDIERE), unde stă marfa
/// culeasă până se încarcă. Un raft se poate bloca (deteriorat, la inventar), cu un motiv:
/// din el nu se mai pune și nu se mai culege.
/// </summary>
public sealed record Location(string Code, string Row, int Column, int Level, string? BlockedReason = null)
{
    public const string ReceivingCode = "RECEPTIE";

    public const string DispatchCode = "EXPEDIERE";

    public static Location Rack(string row, int column, int level) =>
        new(string.Create(CultureInfo.InvariantCulture, $"{row}-{column:00}-{level}"), row, column, level);

    public static Location Receiving() => new(ReceivingCode, "", 0, 0);

    public static Location Dispatch() => new(DispatchCode, "", 0, 0);

    public bool IsReceiving => Code == ReceivingCode;

    public bool IsDispatch => Code == DispatchCode;

    /// <summary>E un raft (nu una dintre zone)?</summary>
    public bool IsRack => !IsReceiving && !IsDispatch;

    public bool IsBlocked => BlockedReason is not null;

    /// <summary>Pentru oameni: „Recepție”, „Expediere” sau codul raftului.</summary>
    public string Title => TitleOf(Code);

    /// <summary>Numele unei locații după cod; null = în afara depozitului (marfa încărcată).</summary>
    public static string TitleOf(string? code) => code switch
    {
        null => "Încărcată",
        ReceivingCode => "Recepție",
        DispatchCode => "Expediere",
        _ => code,
    };

    public Location Block(string reason)
    {
        if (!IsRack)
        {
            throw new InvalidStockMoveException($"Zona de {Title.ToLowerInvariant()} nu se blochează.");
        }
        var text = Texts.Trim(reason);
        if (Texts.Length(text) < 3)
        {
            throw new InvalidStockMoveException("Scrie de ce e blocată locația (de exemplu: raft deteriorat).");
        }

        return this with { BlockedReason = Texts.Left(text, 120) };
    }

    public Location Unblock() => this with { BlockedReason = null };
}
