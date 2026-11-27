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
/// Un refuz e 422 (ProblemDetails): mesajul în <c>detail</c>, iar la import rândurile greșite în <c>problems</c>.
/// Lista e în <see cref="ProductListApiController"/>.
/// </summary>
[ApiController]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class ProductsApiController(ProductService products) : ControllerBase
{
    /// <summary>Cel mai mare fișier de import primit (caractere).</summary>
    private const int MaxCsv = 4_000_000;

    [HttpPut("api/products/{code}")]
    [ProducesResponseType<ProductSaveResponse>(StatusCodes.Status200OK)]
    public Task<ActionResult<ProductSaveResponse>> SaveAsync(string code, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ProductRequest? request, CancellationToken cancellationToken) =>
        StepAsync(async () =>
        {
            var sheet = await products.SaveAsync(
                new ProductSheet(
                    code,
                    request?.Name ?? "",
                    request?.Unit ?? "",
                    request?.PalletLength,
                    request?.PalletWidth,
                    request?.PalletHeight,
                    request?.PalletWeight,
                    request?.PerPallet,
                    Rotation: request?.Rotation,
                    Stackable: request?.Stackable),
                cancellationToken);

            return new ProductSaveResponse(ProductSheetResponse.From(sheet));
        });

    [HttpPost("api/products/import")]
    [ProducesResponseType<ProductImportResponse>(StatusCodes.Status200OK)]
    public Task<ActionResult<ProductImportResponse>> ImportAsync([FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ImportRequest? request, CancellationToken cancellationToken) =>
        StepAsync(async () =>
        {
            var csv = request?.Csv ?? "";
            if (csv.Length > MaxCsv)
            {
                throw new InvalidProductException("Fișierul e prea mare: împarte-l în mai multe.");
            }
            var result = await products.ImportAsync(csv, cancellationToken);

            return new ProductImportResponse(result.Added, result.Updated);
        });

    private async Task<ActionResult<T>> StepAsync<T>(Func<Task<T>> step)
    {
        try
        {
            return await step();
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
public sealed record ProductRequest(
    string? Name,
    string? Unit,
    int? PalletLength,
    int? PalletWidth,
    int? PalletHeight,
    decimal? PalletWeight,
    int? PerPallet,
    string? Rotation = null,
    bool? Stackable = null);

/// <summary>Textul fișierului CSV.</summary>
public sealed record ImportRequest(string? Csv);

/// <summary>Fișa, după salvare.</summary>
public sealed record ProductSaveResponse(ProductSheetResponse Product);

/// <summary>
/// Fișa unui produs: codul, denumirea, unitatea, laturile paletului plin (mm), greutatea lui (kg), bucățile pe
/// palet, dacă se stivuiește, regula de rotație (null: implicită) și rezumatul („Palet 1.200 × 800 × 375 mm · …”).
/// </summary>
public sealed record ProductSheetResponse(
    string Code,
    string Name,
    string Unit,
    int? PalletLength,
    int? PalletWidth,
    int? PalletHeight,
    decimal? PalletWeight,
    int? PerPallet,
    bool? Stackable,
    string? Rotation,
    string Summary)
{
    public static ProductSheetResponse From(ProductSheet sheet) => new(
        sheet.Code,
        sheet.Name,
        sheet.Unit,
        sheet.PalletLength,
        sheet.PalletWidth,
        sheet.PalletHeight,
        sheet.PalletWeight is { } weight ? Quantities.Normalized(weight) : null,
        sheet.PerPallet,
        sheet.Stackable,
        sheet.Rotation,
        ProductService.Summary(sheet));
}

/// <summary>Câte fișe a adăugat importul și câte a schimbat.</summary>
public sealed record ProductImportResponse(int Added, int Updated);
