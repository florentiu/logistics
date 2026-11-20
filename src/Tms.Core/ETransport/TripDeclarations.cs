using System.Globalization;
using System.Text.Json.Nodes;
using Tms.Planning;

namespace Tms.ETransport;

/// <summary>Declarațiile RO e-Transport pentru cursa unei dube din planul de azi, pentru ziua transportului dată.</summary>
public sealed class TripDeclarations(PlanService planning)
{
    /// <summary>Ce trebuie declarat pe cursă: totaluri, obligativitate, erori de schemă.</summary>
    public async Task<JsonObject> SummaryAsync(string vehicleId, DateOnly date, CancellationToken cancellationToken = default)
    {
        var (day, trip, declarations) = await TripAsync(vehicleId, cancellationToken).ConfigureAwait(false);

        var consignments = new JsonArray();
        foreach (var stop in trip.Stops)
        {
            var errors = Declarations.Validate(declarations.Xml(stop.Order, trip.Vehicle, date));
            var consignment = Declarations.Summary(stop.Order, stop.Stop).ToJson();
            consignment["valid"] = errors.Count == 0;
            consignment["errors"] = new JsonArray([.. errors.Take(3).Select(e => (JsonNode?)e)]);
            consignment["file"] = Declarations.FileName(stop.Order, stop.Stop, trip.Vehicle, date);
            consignments.Add(consignment);
        }

        return new JsonObject
        {
            ["vehicle"] = new JsonObject
            {
                ["id"] = trip.Vehicle.Id,
                ["plate"] = trip.Vehicle.Plate,
                ["plateCode"] = Declarations.Plate(trip.Vehicle.Plate),
                ["destination"] = trip.Destination,
            },
            ["date"] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["planConfirmed"] = day.IsConfirmed,
            ["missingCompany"] = new JsonArray([.. declarations.MissingCompanyData().Select(m => (JsonNode?)m)]),
            ["limits"] = new JsonObject { ["kg"] = Declarations.LimitKg, ["lei"] = Declarations.LimitLei },
            ["consignments"] = consignments,
        };
    }

    /// <summary>Declarația unei livrări de pe cursă, verificată pe schema ANAF.</summary>
    public async Task<DeclarationFile> DeclarationAsync(string vehicleId, string orderNumber, DateOnly date, CancellationToken cancellationToken = default)
    {
        var (_, trip, declarations) = await TripAsync(vehicleId, cancellationToken).ConfigureAwait(false);

        var stop = trip.StopFor(orderNumber) ?? throw OrderNotOnTripException.For(orderNumber, trip.Vehicle.Plate);
        var xml = declarations.Xml(stop.Order, trip.Vehicle, date);
        var errors = Declarations.Validate(xml);
        if (errors.Count > 0)
        {
            throw InvalidDeclarationException.For(declarations, errors);
        }

        return new DeclarationFile(Declarations.FileName(stop.Order, stop.Stop, trip.Vehicle, date), xml);
    }

    /// <summary>Toate declarațiile cursei (sau doar cele obligatorii), verificate înainte.</summary>
    public async Task<DeclarationArchive> ArchiveAsync(string vehicleId, DateOnly date, bool onlyRequired, CancellationToken cancellationToken = default)
    {
        var (_, trip, declarations) = await TripAsync(vehicleId, cancellationToken).ConfigureAwait(false);

        var stops = trip.Stops.Where(stop => !onlyRequired || Declarations.IsRequired(stop.Order)).ToList();
        if (stops.Count == 0)
        {
            throw new NothingToDeclareException();
        }

        var files = new OrderedDictionary<string, string>();
        foreach (var stop in stops)
        {
            var xml = declarations.Xml(stop.Order, trip.Vehicle, date);
            var errors = Declarations.Validate(xml);
            if (errors.Count > 0)
            {
                throw InvalidDeclarationException.For(declarations, [$"{stop.Order.Number}: {errors[0]}"]);
            }
            files[Declarations.FileName(stop.Order, stop.Stop, trip.Vehicle, date)] = xml;
        }

        var name = string.Create(CultureInfo.InvariantCulture, $"eTransport_{date:yyyy-MM-dd}_{Declarations.Plate(trip.Vehicle.Plate)}{(onlyRequired ? "_obligatorii" : "")}.zip");

        return new DeclarationArchive(name, files);
    }

    /// <summary>Ziua, cursa dubei și generatorul declarațiilor (cu firma și depozitul din setările zilei).</summary>
    private async Task<(DayPlan Day, Trip Trip, Declarations Declarations)> TripAsync(string vehicleId, CancellationToken cancellationToken)
    {
        var day = await planning.PlanAsync(cancellationToken).ConfigureAwait(false);
        var trip = day.Plan.Trip(vehicleId);
        if (trip is null || trip.IsEmpty)
        {
            throw new TripNotFoundException();
        }

        return (day, trip, new Declarations(day.Settings.Company, day.Settings.Depot));
    }
}

/// <summary>O declarație: numele fișierului și XML-ul.</summary>
public sealed record DeclarationFile(string Name, string Xml);

/// <summary>Declarațiile unei curse: numele arhivei și fișier → XML.</summary>
public sealed record DeclarationArchive(string Name, IReadOnlyDictionary<string, string> Files);
