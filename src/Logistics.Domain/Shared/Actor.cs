namespace Logistics.Domain.Shared;

/// <summary>Cine face o acțiune: un utilizator al firmei sau sistemul (comenzi din consolă, joburi).</summary>
/// <param name="Id">Utilizatorul (null pentru sistem).</param>
/// <param name="Name">Numele, așa cum apare în istoric.</param>
public sealed record Actor(int? Id, string Name)
{
    public static Actor System { get; } = new(null, "Sistem");
}
