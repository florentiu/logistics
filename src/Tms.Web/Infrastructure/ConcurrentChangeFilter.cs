using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Tms.Shared;

namespace Tms.Web.Infrastructure;

/// <summary>
/// Un pas făcut pe date pe care altcineva le-a schimbat între timp
/// (<see cref="ConcurrentChangeException"/>) primește 409, cu mesajul pentru om: în JSON
/// <c>{ "error": "…" }</c>, ca refuzurile de domeniu (422). Pentru orice controller, din orice
/// modul: nimeni nu trebuie să-l prindă singur.
/// </summary>
public sealed class ConcurrentChangeFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not ConcurrentChangeException exception)
        {
            return;
        }
        context.Result = context.HttpContext.Request.WantsJson
            ? new JsonResult(new { error = exception.Message }) { StatusCode = StatusCodes.Status409Conflict }
            : new ContentResult { Content = exception.Message, ContentType = "text/plain; charset=utf-8", StatusCode = StatusCodes.Status409Conflict };
        context.ExceptionHandled = true;
    }
}
