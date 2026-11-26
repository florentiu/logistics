namespace Logistics.Web.Shell;

/// <summary>Secțiunile aplicației, în ordinea din bara de sus.</summary>
public enum Area
{
    Inbound,
    Warehouse,
    Transport,
    Administration,
}

public static class AreaExtensions
{
    extension(Area area)
    {
        public string Value => area switch
        {
            Area.Inbound => "inbound",
            Area.Warehouse => "warehouse",
            Area.Transport => "transport",
            Area.Administration => "admin",
            _ => throw new ArgumentOutOfRangeException(nameof(area), area, null),
        };

        public string Title => area switch
        {
            Area.Inbound => "Sosiri",
            Area.Warehouse => "Depozit",
            Area.Transport => "Transport",
            Area.Administration => "Administrare",
            _ => throw new ArgumentOutOfRangeException(nameof(area), area, null),
        };

        public string Description => area switch
        {
            Area.Inbound => "Avize, poartă, rampe, recepție, containere, simulări de încărcare",
            Area.Warehouse => "Stoc, depozitare, locații",
            Area.Transport => "Comenzi, plan, curse, expedieri",
            Area.Administration => "Firma și regulile",
            _ => throw new ArgumentOutOfRangeException(nameof(area), area, null),
        };

        /// <summary>În bara de sus; Administrarea e în meniul contului.</summary>
        public bool InShellBar => area != Area.Administration;
    }
}
