using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Tms.Web.Infrastructure;

/// <summary>
/// O cerere fără tokenul CSRF al paginii (sau cu unul vechi) primește 419, ca în Laravel
/// („Pagina a expirat”). Tokenul vine din formular (<c>_token</c>) sau, de la JavaScript, din
/// antetul <c>X-CSRF-TOKEN</c>.
/// </summary>
public sealed class CsrfExpiredFilter : IAlwaysRunResultFilter
{
    public const int PageExpired = 419;

    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is IAntiforgeryValidationFailedResult)
        {
            context.Result = context.HttpContext.Request.WantsJson
                ? new JsonResult(new { message = "CSRF token mismatch." }) { StatusCode = PageExpired }
                : new StatusCodeResult(PageExpired);
        }
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }
}
