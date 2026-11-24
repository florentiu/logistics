namespace Logistics.Web.Accounts;

/// <summary>Permisiunile cerute pe rute (<c>[Authorize(Permissions.…)]</c>); politicile lor sunt în <see cref="AccountServices"/>.</summary>
public static class Permissions
{
    /// <summary>Schimbarea setărilor (și aranjarea panoului, integrarea transportatorilor) este rezervată administratorului.</summary>
    public const string ChangeSettings = "setari.schimba";

    /// <summary>Configurația depozitului (hala, rafturile, zonele, clasele de marfă) și publicarea ei: administratorul și șeful de depozit.</summary>
    public const string ConfigureWarehouse = "depozit.configureaza";
}
