using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Platform.Modules;

/// <summary>
/// Un modul al platformei: o funcție a produsului (comenzi, planificare, foi colete ...), cu
/// tot ce ține de ea, într-un proiect al lui (<c>src/Modules/Logistics.&lt;Nume&gt;</c>): logica
/// în <c>Domain/</c>, fără framework, iar alături partea de ASP.NET. Clasa asta descrie partea de
/// ASP.NET: legăturile (DI), meniul, căutarea, ce e de rezolvat și permisiunile.
/// </summary>
/// <remarks>
/// Un modul nou: un proiect <c>src/Modules/Logistics.&lt;Nume&gt;</c>, cu o clasă care extinde
/// <see cref="Module"/> (și, după nevoie, <c>Domain/</c>, <c>Http/</c>, <c>Infrastructure/</c>,
/// <c>Views/&lt;Nume&gt;/</c>), plus un rând în <c>InstalledModules</c>, în gazdă. Controller-ele
/// din proiectul lui sunt ale lui: cât e oprit, răspund cu 404 (<see cref="RequireModuleAttribute"/>).
/// Restul aplicației nu se schimbă.
/// </remarks>
public abstract class Module
{
    /// <summary>Identificatorul: în alegerea firmei și la comanda <c>modules</c>.</summary>
    public abstract string Id { get; }

    /// <summary>Numele, pentru oameni.</summary>
    public abstract string Title { get; }

    /// <summary>Modulele fără de care nu poate fi pornit.</summary>
    public virtual IReadOnlyList<string> Requires => [];

    /// <summary>Poate fi oprit? (Platforma nu poate.)</summary>
    public virtual bool Optional => true;

    /// <summary>
    /// Legăturile din DI: interfața din <c>Domain/</c> → implementarea. Se fac pentru toate
    /// modulele, pornite sau nu, pentru că un modul îl folosește pe altul prin <c>Domain/</c>-ul lui.
    /// </summary>
    public virtual void Register(IServiceCollection services)
    {
    }

    /// <summary>Paginile lui, fiecare în secțiunea ei (<see cref="Area"/>).</summary>
    public virtual IReadOnlyList<MenuItem> Menu => [];

    /// <summary>Ce se poate căuta în el din căutarea aplicației (Ctrl K): clase <see cref="Search.ISearchSource"/>.</summary>
    public virtual IReadOnlyList<Type> Search => [];

    /// <summary>Ce e de rezolvat în el acum (bara de sus, panoul principal): clase <see cref="Attention.IAttentionSource"/>.</summary>
    public virtual IReadOnlyList<Type> Attention => [];

    /// <summary>Permisiune → cine o are (o politică de autorizare ASP.NET Core). Pe o rută: <c>[Authorize(„nume”)]</c>.</summary>
    public virtual IReadOnlyDictionary<string, Action<AuthorizationPolicyBuilder>> Permissions =>
        new Dictionary<string, Action<AuthorizationPolicyBuilder>>();

    /// <summary>Furnizorii din bara de status (Assets/status/&lt;nume&gt;.js).</summary>
    public virtual IReadOnlyList<string> StatusBar => [];

    /// <summary>
    /// View-ul paginii principale (/), dacă are unul (calea Razor, de exemplu
    /// <c>~/Views/Planning/Dashboard.cshtml</c>). Îl folosește primul modul pornit care îl are.
    /// </summary>
    public virtual string? Home => null;
}
