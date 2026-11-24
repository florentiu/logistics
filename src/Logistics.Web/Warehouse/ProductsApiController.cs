using System.Text.Json.Nodes;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Products;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Logistics.Web.Warehouse;

/// <summary>
/// Fișele produselor (<see cref="ProductService"/>), pentru capacitatea locațiilor:
/// <code>
/// PUT  /api/products/{code}     { name, unit, length, width, height, weight, perPallet,   fișa (nouă sau peste cea veche)
///                                 rotation }   rotation: cheia regulii (StockRotation) sau null (implicită)
/// POST /api/products/import     { csv }   multe fișe deodată (ProductCsv), toate sau niciuna
/// </code>
/// Fișele le completează oricine lucrează în depozit (ca stocul); configurația depozitului rămâne a administratorului.
/// </summary>
[ApiController]
public sealed class ProductsApiController(ProductService products) : Controller
{
    /// <summary>Cel mai mare fișier de import primit (caractere).</summary>
    private const int MaxCsv = 4_000_000;

    [HttpPut("api/products/{code}")]
    public Task<IActionResult> SaveAsync(string code, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ProductRequest? request, CancellationToken cancellationToken) =>
        StepAsync(async () =>
        {
            var sheet = await products.SaveAsync(
                new ProductSheet(code, request?.Name ?? "", request?.Unit ?? "", request?.Length, request?.Width, request?.Height, request?.Weight, request?.PerPallet, Rotation: request?.Rotation),
                cancellationToken);

            return new JsonObject { ["product"] = Json(sheet) };
        });

    [HttpPost("api/products/import")]
    public Task<IActionResult> ImportAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ImportRequest? request, CancellationToken cancellationToken) =>
        StepAsync(async () =>
        {
            var csv = request?.Csv ?? "";
            if (csv.Length > MaxCsv)
            {
                throw new InvalidProductException("Fișierul e prea mare: împarte-l în mai multe.");
            }
            var result = await products.ImportAsync(csv, cancellationToken);

            return new JsonObject { ["added"] = result.Added, ["updated"] = result.Updated };
        });

    /// <summary>Fișa ca JSON (pentru pagina Produse).</summary>
    public static JsonObject Json(ProductSheet sheet) => new()
    {
        ["code"] = sheet.Code,
        ["name"] = sheet.Name,
        ["unit"] = sheet.Unit,
        ["length"] = sheet.Length,
        ["width"] = sheet.Width,
        ["height"] = sheet.Height,
        ["weight"] = sheet.Weight is { } weight ? Quantities.Normalized(weight) : null,
        ["perPallet"] = sheet.PerPallet,
        ["rotation"] = sheet.Rotation,
        ["summary"] = ProductService.Summary(sheet),
    };

    private async Task<IActionResult> StepAsync(Func<Task<JsonObject>> step)
    {
        try
        {
            return Json(await step());
        }
        catch (InvalidProductException refused)
        {
            var problem = new ProblemDetails { Detail = refused.Message, Status = StatusCodes.Status422UnprocessableEntity };
            if (refused.Errors.Count > 0)
            {
                problem.Extensions["problems"] = refused.Errors;
            }

            return UnprocessableEntity(problem);
        }
    }
}

/// <summary>Fișa unui produs: denumirea și unitatea (goale: cele știute), laturile (mm), greutatea (kg), bucățile pe palet și regula de rotație (null: implicită).</summary>
public sealed record ProductRequest(string? Name, string? Unit, int? Length, int? Width, int? Height, decimal? Weight, int? PerPallet, string? Rotation = null);

/// <summary>Textul fișierului CSV.</summary>
public sealed record ImportRequest(string? Csv);
