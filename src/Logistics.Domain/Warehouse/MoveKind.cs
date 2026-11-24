namespace Logistics.Domain.Warehouse;

/// <summary>Felul unei mișcări de stoc.</summary>
public enum MoveKind
{
    /// <summary>Marfa bună de la o recepție intră în zona de recepție.</summary>
    Receipt,

    /// <summary>Din zona de recepție pe un raft.</summary>
    Putaway,

    /// <summary>De pe raft în zona de expediere, pentru o comandă.</summary>
    Pick,

    /// <summary>Din zona de expediere în camion: iese din depozit.</summary>
    Dispatch,

    /// <summary>De pe un raft pe altul (marfa își păstrează ora recepției).</summary>
    Relocate,
}

public static class MoveKindExtensions
{
    extension(MoveKind kind)
    {
        /// <summary>Cheia salvată („putaway”).</summary>
        public string Value => kind switch
        {
            MoveKind.Receipt => "receipt",
            MoveKind.Putaway => "putaway",
            MoveKind.Pick => "pick",
            MoveKind.Dispatch => "dispatch",
            MoveKind.Relocate => "relocate",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        public string Title => kind switch
        {
            MoveKind.Receipt => "Intrare din recepție",
            MoveKind.Putaway => "Depozitare",
            MoveKind.Pick => "Culegere",
            MoveKind.Dispatch => "Încărcare",
            MoveKind.Relocate => "Mutare între rafturi",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    extension(MoveKind)
    {
        public static MoveKind? TryFrom(string value) => value switch
        {
            "receipt" => MoveKind.Receipt,
            "putaway" => MoveKind.Putaway,
            "pick" => MoveKind.Pick,
            "dispatch" => MoveKind.Dispatch,
            "relocate" => MoveKind.Relocate,
            _ => null,
        };
    }
}
