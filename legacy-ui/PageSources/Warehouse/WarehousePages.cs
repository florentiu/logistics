namespace Logistics.Web.Warehouse;

/// <summary>Pagina Configurație: dacă omul o poate schimba și starea editorului (<see cref="LayoutStateResponse"/>, ca <c>GET /api/warehouse/layout</c>), ca JSON.</summary>
public sealed record LayoutPage(bool CanEdit, string State);
