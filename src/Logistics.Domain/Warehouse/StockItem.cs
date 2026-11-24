namespace Logistics.Domain.Warehouse;

/// <summary>
/// Cât e dintr-un produs într-o locație și de când e în depozit cea mai veche marfă de acolo
/// (<paramref name="Since"/>, ora recepției ei). Marfa își păstrează ora recepției oricât s-ar
/// muta. Dintr-o locație pleacă întâi ce expiră mai repede, apoi cea mai veche marfă (FEFO, vezi
/// <see cref="Lots"/>); loturile, cu numărul și data lor, sunt în <see cref="StockLot"/>.
/// </summary>
/// <param name="Location">Codul locației.</param>
/// <param name="ProductCode">Codul produsului (SKU).</param>
/// <param name="ProductName">Numele produsului, cum îl știe acum ERP-ul.</param>
/// <param name="Unit">Unitatea de măsură.</param>
/// <param name="Quantity">Cât e în locație.</param>
/// <param name="Since">Ora recepției celei mai vechi mărfi din locație.</param>
/// <param name="Expires">Cea mai apropiată dată de expirare a loturilor din locație (null: niciunul nu expiră).</param>
public sealed record StockItem(string Location, string ProductCode, string ProductName, string Unit, decimal Quantity, DateTimeOffset Since, DateOnly? Expires = null);
