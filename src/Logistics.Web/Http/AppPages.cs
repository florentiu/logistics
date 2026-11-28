using Logistics.Domain.Shared;
using Logistics.Web.Accounts;

namespace Logistics.Web.Http;

/// <summary>
/// Adresa completă a unei pagini din aplicația React (<see cref="Frontend"/>), de exemplu în codurile QR de pe foi.
/// Adresa aplicației se citește când e nevoie de ea: comenzile din terminal, care nu fac pagini, merg și fără ea.
/// </summary>
public sealed class AppPages(IConfiguration configuration) : IUrlGenerator
{
    public Uri To(string path) => new(Frontend.Load(configuration).Page("/" + path.TrimStart('/')));
}
