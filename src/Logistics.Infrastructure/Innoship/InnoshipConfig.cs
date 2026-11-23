namespace Logistics.Infrastructure.Innoship;

/// <summary>
/// Contul Innoship al firmei, pentru un transportator: cheia API, locația (depozitul înregistrat
/// în Innoship, de unde pleacă coletele) și, opțional, curierul și serviciul. Fără curier,
/// Innoship alege singur, după regulile din contul firmei.
/// </summary>
/// <param name="ApiKey">Cheia API (din secretele firmei).</param>
/// <param name="Location">Locația din contul Innoship.</param>
/// <param name="CourierId">Curierul ales, sau null (alege Innoship).</param>
/// <param name="ServiceId">Serviciul (implicit 1).</param>
/// <param name="ApiUrl">Adresa API-ului (null = cea de producție).</param>
/// <param name="QueryUrl">Adresa urmăririi (null = cea de producție).</param>
internal sealed record InnoshipConfig(string ApiKey, string Location, int? CourierId = null, int ServiceId = 1, Uri? ApiUrl = null, Uri? QueryUrl = null)
{
    public Uri Api => ApiUrl ?? new Uri("https://api.innoship.com");

    public Uri Query => QueryUrl ?? new Uri("https://query.innoship.com");
}
