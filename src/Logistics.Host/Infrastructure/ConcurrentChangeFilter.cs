using Logistics.Kernel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Logistics.Host.Infrastructure;

/// <summary>
/// Un pas făcut pe date pe care altcineva le-a schimbat între timp
/// (<see cref="ConcurrentChangeException"/>) primește 409, ca ProblemDetails cu mesajul pentru
/// om în <c>detail</c>. Pentru orice controller, din orice modul: nimeni nu trebuie să-l prindă singur.
/// </summary>
public sealed class ConcurrentChangeFilter(ProblemDetailsFactory problems) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not ConcurrentChangeException exception)
        {
            return;
        }
        context.Result = new ObjectResult(problems.CreateProblemDetails(context.HttpContext, StatusCodes.Status409Conflict, detail: exception.Message))
        {
            StatusCode = StatusCodes.Status409Conflict,
        };
        context.ExceptionHandled = true;
    }
}
