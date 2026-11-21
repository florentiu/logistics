using System.Globalization;

namespace Tms.Web.Infrastructure;

public static class HttpRequests
{
    /// <summary>O adresă a API-ului (<c>/api/...</c>): erorile ei sunt ProblemDetails, nu pagini.</summary>
    public static bool IsApi(string path) => new PathString(path).StartsWithSegments("/api", StringComparison.Ordinal);

    extension(HttpRequest request)
    {
        /// <summary>Ziua din <c>?date=yyyy-MM-dd</c> (livrarea, transportul); fără ea, sau cu una care nu există, mâine.</summary>
        public string Day(TimeProvider clock) =>
            (request.AskedDay ?? DateOnly.FromDateTime(clock.GetLocalNow().DateTime).AddDays(1)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>Ziua din <c>?date=yyyy-MM-dd</c> (sosirile, rampele); fără ea, sau cu una care nu există, azi.</summary>
        public DateOnly DayOrToday(TimeProvider clock) =>
            request.AskedDay ?? DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        /// <summary>Ziua din <c>?date=yyyy-MM-dd</c>, dacă e una care există (încărcarea, unde lipsa înseamnă ultimul plan confirmat).</summary>
        public DateOnly? AskedDay =>
            DateOnly.TryParseExact(request.Query["date"].ToString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
    }
}
