using System.Text.Json;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Logistics.Platform.Http;

public static class ApiProblems
{
    /// <summary>
    /// Erorile unei validări, câmp → primul mesaj, cu numele câmpurilor ca în JSON
    /// („Carriers[0].Name” → „carriers[0].name”), ca pagina să le pună lângă câmpuri.
    /// </summary>
    public static IEnumerable<KeyValuePair<string, string>> Errors(ValidationResult result) =>
        result.Errors
            .GroupBy(error => error.PropertyName)
            .Select(field => KeyValuePair.Create(
                string.Join('.', field.Key.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName)),
                field.First().ErrorMessage));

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
