using FluentValidation;
using Logistics.Domain.Geo;
using Logistics.Domain.Settings.Transport;
using Logistics.Domain.Warehouse.Rotation;

namespace Logistics.Domain.Settings;

/// <summary>
/// Regulile setărilor (FluentValidation), după <see cref="SettingsSubmission.Prepare"/>: orele,
/// depozitul, pragurile, firma, transportatorii și transportatorul fiecărei zone.
/// </summary>
public sealed partial class SettingsValidator : AbstractValidator<SettingsDocument>
{
    public const string Positive = "Trebuie să fie un număr pozitiv.";

    public SettingsValidator()
    {
        RuleFor(s => s.Cutoff).Matches(TimePattern()).WithMessage("Ora nu e validă.");
        RuleFor(s => s.PlanningEnd).Matches(TimePattern()).WithMessage("Ora nu e validă.")
            .DependentRules(() => RuleFor(s => s.PlanningEnd)
                .Must((s, end) => string.CompareOrdinal(end, s.Cutoff) > 0)
                .When(s => TimePattern().IsMatch(s.Cutoff))
                .WithMessage("Trebuie să fie după ora limită pentru comenzi."));
        RuleFor(s => s.Depot).Must(depot => Locations.City(depot) is not null).WithMessage("Alege o localitate din listă.");
        RuleFor(s => s.Rotation).Must(rotation => StockRotation.Find(rotation) is not null).WithMessage("Alege o regulă din listă.");

        // un câmp gol vine null: trebuie completat, nu luat drept 0
        RuleFor(s => s.BigParcels).NotNull().WithMessage(Positive).GreaterThanOrEqualTo(0).WithMessage(Positive);
        RuleFor(s => s.BigM3).NotNull().WithMessage(Positive).GreaterThanOrEqualTo(0).WithMessage(Positive);
        RuleFor(s => s.MaxRouteKm).NotNull().WithMessage(Positive).GreaterThanOrEqualTo(0).WithMessage(Positive);
        RuleFor(s => s.MaxDetourKm).NotNull().WithMessage(Positive).GreaterThanOrEqualTo(0).WithMessage(Positive);
        RuleFor(s => s.MaxDetourBigKm).NotNull().WithMessage(Positive).GreaterThanOrEqualTo(0).WithMessage(Positive);
        RuleFor(s => s.CostPerKm).NotNull().WithMessage(Positive).GreaterThanOrEqualTo(0).WithMessage(Positive);

        RuleFor(s => s.Company.Name).NotEmpty().WithMessage("Completează denumirea firmei.")
            .MaximumLength(200).WithMessage("Cel mult {MaxLength} de caractere.");
        RuleFor(s => s.Company.Cui).Must(cui => cui.Length == 0 || Company.IsValidCui(cui)).WithMessage("CUI-ul are doar cifre (fără RO).");
        RuleFor(s => s.Company.Street).MaximumLength(100).WithMessage("Cel mult {MaxLength} de caractere.");
        RuleFor(s => s.Company.Number).MaximumLength(20).WithMessage("Cel mult {MaxLength} de caractere.");
        RuleFor(s => s.Company.PostalCode).MaximumLength(20).WithMessage("Cel mult {MaxLength} de caractere.");

        RuleFor(s => s.Carriers).NotEmpty().WithMessage("Adaugă cel puțin un transportator.");
        RuleForEach(s => s.Carriers).ChildRules(carrier =>
        {
            carrier.RuleFor(c => c.Name).NotEmpty().WithMessage("Completează numele transportatorului.")
                .MaximumLength(60).WithMessage("Cel mult {MaxLength} de caractere.");
            carrier.RuleFor(c => c.PerParcel).NotNull().WithMessage(Positive).GreaterThanOrEqualTo(0).WithMessage(Positive);
            carrier.RuleFor(c => c.Integration).Must(Carrier.Integrations.ContainsKey).WithMessage("Alege una dintre integrări.");
            carrier.When(c => c.Integration == Carrier.InnoshipIntegration && c.Options is not null, () =>
            {
                carrier.RuleFor(c => c.Options!.Location).NotEmpty().WithMessage("Completează locația din contul Innoship.")
                    .MaximumLength(50).WithMessage("Cel mult {MaxLength} de caractere.");
                carrier.RuleFor(c => c.Options!.CourierId).GreaterThan(0).WithMessage("Trebuie să fie un număr întreg pozitiv.");
                carrier.RuleFor(c => c.Options!.ServiceId).GreaterThan(0).WithMessage("Trebuie să fie un număr întreg pozitiv.");
            });
        });

        // fiecare zonă trimite la un transportator din listă
        RuleFor(s => s.SmallByZone).Custom((zones, context) =>
        {
            var ids = context.InstanceToValidate.Carriers.Select(c => c.Id).ToHashSet();
            foreach (var zone in Locations.Zones.Keys)
            {
                if (!zones.TryGetValue(zone, out var id) || !ids.Contains(id))
                {
                    context.AddFailure($"{nameof(SettingsDocument.SmallByZone)}[{zone}]", "Alege un transportator.");
                }
            }
        });
    }

    [System.Text.RegularExpressions.GeneratedRegex("^([01][0-9]|2[0-3]):[0-5][0-9]$")]
    private static partial System.Text.RegularExpressions.Regex TimePattern();
}
