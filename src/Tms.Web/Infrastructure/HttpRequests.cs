using System.Globalization;
using Microsoft.AspNetCore.Diagnostics;

namespace Tms.Web.Infrastructure;

public static class HttpRequests
{
    extension(HttpRequest request)
    {
        /// <summary>
        /// Răspunsul trebuie să fie JSON, nu o pagină: o adresă din <c>/api</c>, o cerere din
        /// JavaScript (<c>X-Requested-With: XMLHttpRequest</c>) sau una care cere JSON (ca
        /// <c>expectsJson()</c> din Laravel). Pe pagina de eroare contează adresa cerută, nu
        /// <c>/errors/...</c>.
        /// </summary>
        public bool WantsJson
        {
            get
            {
                var features = request.HttpContext.Features;
                var path = features.Get<IStatusCodeReExecuteFeature>()?.OriginalPath
                    ?? features.Get<IExceptionHandlerPathFeature>()?.Path
                    ?? request.Path.Value;
                if (new PathString(path).StartsWithSegments("/api", StringComparison.Ordinal))
                {
                    return true;
                }
                var accept = request.Headers.Accept.ToString();
                var ajax = request.Headers.XRequestedWith == "XMLHttpRequest";
                var acceptsAnything = accept.Length == 0 || accept.Contains("*/*", StringComparison.Ordinal) || accept == "*";

                return (ajax && acceptsAnything) || accept.Contains("/json", StringComparison.Ordinal) || accept.Contains("+json", StringComparison.Ordinal);
            }
        }

        /// <summary>
        /// Ziua din <c>?date=yyyy-MM-dd</c> (livrarea, transportul); fără ea, sau cu una care nu
        /// există, mâine (ca <c>dayParam()</c> din Laravel).
        /// </summary>
        public string Day(TimeProvider clock) =>
            (request.AskedDay ?? DateOnly.FromDateTime(clock.GetLocalNow().DateTime).AddDays(1)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>
        /// Ziua din <c>?date=yyyy-MM-dd</c> (sosirile, rampele); fără ea, sau cu una care nu
        /// există, azi (ca <c>InboundController::day()</c> din Laravel).
        /// </summary>
        public DateOnly DayOrToday(TimeProvider clock) =>
            request.AskedDay ?? DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        /// <summary>Ziua din <c>?date=yyyy-MM-dd</c>, dacă e una care există (încărcarea, unde lipsa înseamnă ultimul plan confirmat).</summary>
        public DateOnly? AskedDay =>
            DateOnly.TryParseExact(request.Query["date"].ToString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
    }
}
