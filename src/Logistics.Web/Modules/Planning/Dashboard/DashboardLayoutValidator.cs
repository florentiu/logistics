using FluentValidation;

namespace Logistics.Web.Modules.Planning.Dashboard;

/// <summary>
/// Regulile unei aranjări (FluentValidation): widgeturi cunoscute, fiecare o dată, în grilă, nu mai
/// mici decât minimul lor și fără să se suprapună. Pagina le respectă singură; serverul le verifică
/// pentru că aranjarea se desenează din ce e salvat.
/// </summary>
public sealed class DashboardLayoutValidator : AbstractValidator<DashboardLayout>
{
    public DashboardLayoutValidator()
    {
        // fără listă e alt document: API-ul îl refuză la citire (400), iar DashboardLayouts ia aranjarea implicită
        RuleForEach(layout => layout.Widgets).NotNull().WithMessage("Lipsește widgetul.").ChildRules(widget =>
        {
            widget.RuleFor(w => w.Id).Must(id => DashboardLayout.Kind(id) is not null).WithMessage("Widget necunoscut.");
            widget.When(w => DashboardLayout.Kind(w.Id) is not null, () =>
            {
                widget.RuleFor(w => w.X).InclusiveBetween(0, DashboardLayout.Columns - 1).WithMessage("Widgetul iese din grilă.");
                widget.RuleFor(w => w.W).Must((w, width) => width >= DashboardLayout.Kind(w.Id)!.MinW && w.X + width <= DashboardLayout.Columns)
                    .WithMessage("Widgetul e prea îngust sau iese din grilă.");
                widget.RuleFor(w => w.Y).InclusiveBetween(0, DashboardLayout.MaxTop).WithMessage("Widgetul iese din grilă.");
                widget.RuleFor(w => w.H).Must((w, height) => height >= DashboardLayout.Kind(w.Id)!.MinH && height <= DashboardLayout.MaxHeight)
                    .WithMessage($"Widgetul e prea scund sau mai înalt de {DashboardLayout.MaxHeight} de rânduri.");
            });
        });

        RuleFor(layout => layout.Widgets)
            .Must(widgets => widgets.Where(w => w is not null).GroupBy(w => w.Id).All(same => same.Count() == 1))
            .WithMessage("Un widget apare de două ori.")
            .Must(widgets => !Overlap(widgets))
            .WithMessage("Widgeturile se suprapun.")
            .When(layout => layout.Widgets is not null);
    }

    private static bool Overlap(IReadOnlyList<DashboardWidget> widgets)
    {
        var placed = widgets.Where(w => w is not null).ToList();
        for (var i = 0; i < placed.Count; i++)
        {
            for (var j = i + 1; j < placed.Count; j++)
            {
                var (a, b) = (placed[i], placed[j]);
                if (a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
