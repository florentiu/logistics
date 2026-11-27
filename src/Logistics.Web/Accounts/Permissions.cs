namespace Logistics.Web.Accounts;

/// <summary>Permisiunile cerute pe rute (<c>[Authorize(Permissions.…)]</c>); politicile lor sunt în <see cref="AccountServices"/>.</summary>
public static class Permissions
{
    /// <summary>
    /// Schimbarea setărilor (și aranjarea panoului, integrarea transportatorilor, configurația
    /// depozitului) este rezervată administratorului.
    /// </summary>
    public const string ChangeSettings = "setari.schimba";

    /// <summary>Toate permisiunile, de exemplu pentru ce poate omul din cont (<see cref="MeApiController"/>).</summary>
    public static IReadOnlyList<string> All { get; } = [ChangeSettings];
}
