using Microsoft.AspNetCore.Mvc;

namespace Tms.Web.Infrastructure;

public static class ApiProblems
{
    extension(ControllerBase controller)
    {
        /// <summary>
        /// Un formular respins: 422, ProblemDetails cu mesajul în <c>detail</c> și erorile pe câmpuri
        /// în <c>errors</c> (câmp → mesaje), ca la validarea modelelor din ASP.NET Core.
        /// </summary>
        public ObjectResult FieldErrors(string detail, IEnumerable<KeyValuePair<string, string>> errors)
        {
            foreach (var (field, message) in errors)
            {
                controller.ModelState.AddModelError(field, message);
            }

            return controller.ValidationProblem(detail: detail, statusCode: StatusCodes.Status422UnprocessableEntity, modelStateDictionary: controller.ModelState) as ObjectResult
                ?? throw new InvalidOperationException("ValidationProblem nu a dat un ObjectResult.");
        }
    }
}
