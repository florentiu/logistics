namespace Logistics.Domain.Containers;

/// <summary>
/// O platformă de urmărire a containerelor (Adapter): îi dă codul și primește răspunsul în forma
/// aplicației (<see cref="ContainerTrack"/>). Fiecare platformă are o clasă în infrastructură; ce
/// e specific ei (adrese, câmpuri, coduri) nu iese de acolo. Una nouă = încă o clasă înregistrată
/// în DI. Pe care o întrebăm, alege <see cref="ContainerSources"/>.
/// </summary>
public interface IContainerSource
{
    /// <summary>Cheia sursei, în setări și în baza de date („traqo”).</summary>
    string Key { get; }

    /// <summary>Numele, pentru oameni („Traqo”).</summary>
    string Name { get; }

    /// <summary>Ce știe sursa despre container. Fără excepții: orice eșec e un răspuns.</summary>
    Task<SourceAnswer> TrackAsync(ContainerNumber number, CancellationToken cancellationToken = default);
}

/// <summary>Cum a răspuns o sursă.</summary>
public enum SourceResult
{
    /// <summary>Are containerul: <see cref="SourceAnswer.Track"/>.</summary>
    Found,

    /// <summary>L-a primit, dar datele vin mai târziu.</summary>
    Pending,

    /// <summary>Nu-l găsește la nicio linie.</summary>
    NotFound,

    /// <summary>S-a terminat cota de containere noi a contului.</summary>
    LimitReached,

    /// <summary>Cheia API lipsește sau nu e primită.</summary>
    NoAccess,

    /// <summary>Nu răspunde acum (sau cere o pauză); se încearcă din nou mai târziu.</summary>
    Unavailable,
}

/// <summary>
/// Răspunsul unei surse: rezultatul, mesajul pentru om (gol când a găsit containerul), datele și,
/// opțional, de când are rost să fie întrebată din nou (sursa nu are date noi înainte, sau cere o pauză).
/// </summary>
public sealed record SourceAnswer(SourceResult Result, string Message = "", ContainerTrack? Track = null, DateTimeOffset? AskAgainAt = null)
{
    public static SourceAnswer Found(ContainerTrack track, DateTimeOffset? askAgainAt = null) => new(SourceResult.Found, "", track, askAgainAt);
}
