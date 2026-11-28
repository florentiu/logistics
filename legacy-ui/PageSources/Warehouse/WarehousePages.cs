namespace Logistics.Web.Warehouse;

/// <summary>Pagina Configurație: dacă omul o poate schimba și starea editorului (<see cref="LayoutJson.StateAsync"/>), ca JSON.</summary>
public sealed record LayoutPage(bool CanEdit, string State);
