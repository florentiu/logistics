namespace Logistics.Web.Shell;

/// <summary>Paginile listelor din API: numerele și linkurile paginilor le face aplicația React (<c>web/src/ui/pager.tsx</c>).</summary>
public static class Pager
{
    /// <summary>Câte rânduri are pagina unei liste care nu lasă omul să aleagă (Comenzi lasă).</summary>
    public const int DefaultPerPage = 50;
}
