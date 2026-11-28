namespace Logistics.Web.Http;

public static class HttpRequests
{
    /// <summary>O adresă a API-ului (<c>/api/...</c>): erorile ei sunt ProblemDetails, nu pagini.</summary>
    public static bool IsApi(string path) => new PathString(path).StartsWithSegments("/api", StringComparison.Ordinal);
}
