namespace Logistics.Web.Warehouse;

/// <summary>
/// Pagina Locații în 3D (<c>?view=3d</c>; harta și etichetele sunt în aplicația React, din
/// <see cref="LocationsApiController"/>): ce s-a căutat și ce s-a găsit (<see cref="LocationSearch"/>), câte locații
/// sunt blocate și JSON-ul scenei (<see cref="LocationsScene"/>).
/// </summary>
public sealed record LocationsPage(string Query, IReadOnlyList<Domain.Warehouse.Location> Results, int Blocked, string Scene)
{
    public bool IsScene => true;

    public bool IsSearching => Query.Length > 0;
}

/// <summary>Pagina Configurație: dacă omul o poate schimba și starea editorului (<see cref="LayoutJson.StateAsync"/>), ca JSON.</summary>
public sealed record LayoutPage(bool CanEdit, string State);
