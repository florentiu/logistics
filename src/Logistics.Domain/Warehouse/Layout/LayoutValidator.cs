using System.Text.RegularExpressions;
using FluentValidation;
using FluentValidation.Results;

namespace Logistics.Domain.Warehouse.Layout;

/// <summary>
/// Regulile configurației depozitului (FluentValidation), în două trepte:
/// <list type="bullet">
/// <item>
/// <b>structura</b> (regulile implicite): documentul e întreg, codurile și măsurile sunt în limite,
/// rândurile și id-urile sunt unice, clasele de marfă există. O ciornă se salvează doar așa: din ea
/// se desenează depozitul.
/// </item>
/// <item>
/// <b>așezarea</b> (<see cref="Placement"/>): rafturile în hală, nu unul peste altul, nu peste stâlpi
/// sau peste zonele care trebuie să rămână libere, cu culoarul liber în față; zonele în hală; rampele
/// pe pereți, nu una peste alta. Se cere la publicare: o ciornă poate fi încă în lucru.
/// </item>
/// </list>
/// Mesajele numesc rândul, zona sau rampa; câmpul e al elementului din listă (<c>Racks[3]</c>).
/// </summary>
public sealed partial class LayoutValidator : AbstractValidator<WarehouseLayout>
{
    public const string Placement = "Placement";

    /// <summary>Cel mult atâtea locații într-un depozit (desenul și publicarea rămân rapide).</summary>
    public const int MaxLocations = 100_000;

    private const string TooLong = "Cel mult {MaxLength} de caractere.";

    public LayoutValidator()
    {
        RuleFor(layout => layout).Must(Complete).OverridePropertyName("Layout").WithMessage("Configurația nu e întreagă: lipsesc părți din document.");

        When(Complete, () =>
        {
            RuleFor(layout => layout.Version).Equal(WarehouseLayout.Schema).WithMessage("Documentul e dintr-o versiune pe care aplicația nu o cunoaște.");

            RuleFor(layout => layout.Building.Length).InclusiveBetween(5_000, 1_000_000).WithMessage("Lungimea halei e între 5 și 1.000 m.");
            RuleFor(layout => layout.Building.Width).InclusiveBetween(5_000, 1_000_000).WithMessage("Lățimea halei e între 5 și 1.000 m.");
            RuleFor(layout => layout.Building.Height).InclusiveBetween(2_500, 50_000).WithMessage("Înălțimea halei e între 2,5 și 50 m.");
            RuleFor(layout => layout.Building.ColumnSpacing).InclusiveBetween(2_000, 100_000).When(layout => layout.Building.ColumnSpacing is not null)
                .WithMessage("Stâlpii sunt la 2–100 m unul de altul.");
            RuleFor(layout => layout.Building.PurlinSpacing).InclusiveBetween(1_000, 100_000).When(layout => layout.Building.PurlinSpacing is not null)
                .WithMessage("Panele sunt la 1–100 m una de alta.");
            RuleFor(layout => layout.MinAisle).InclusiveBetween(800, 10_000).When(layout => layout.MinAisle is not null)
                .WithMessage("Culoarul are între 0,8 și 10 m.");

            RuleFor(layout => layout.StorageClasses.Count).LessThanOrEqualTo(100).OverridePropertyName("StorageClasses").WithMessage("Cel mult 100 de clase de marfă.");
            RuleForEach(layout => layout.StorageClasses).ChildRules(storageClass =>
            {
                storageClass.RuleFor(c => c.Id).NotEmpty().WithMessage("Clasa nu are id.").MaximumLength(40).WithMessage(TooLong);
                storageClass.RuleFor(c => c.Name).NotEmpty().WithMessage("Completează numele clasei.").MaximumLength(40).WithMessage(TooLong);
                storageClass.RuleFor(c => c.Color).Matches(HexColor()).WithMessage("Culoarea e de forma #2563eb.");
                storageClass.RuleFor(c => c.Mode).Must(mode => mode is StorageClass.Preferred or StorageClass.Exclusive).WithMessage("Alege: rândurile clasei o preferă sau o primesc doar pe ea.");
                storageClass.RuleFor(c => c.Prefixes.Count).LessThanOrEqualTo(200).OverridePropertyName("Prefixes").WithMessage("Cel mult 200 de începuturi de cod.");
                storageClass.RuleForEach(c => c.Prefixes).NotEmpty().WithMessage("Un început de cod e gol.").MaximumLength(40).WithMessage(TooLong);
                storageClass.RuleFor(c => c.Products.Count).LessThanOrEqualTo(5_000).OverridePropertyName("Products").WithMessage("Cel mult 5.000 de coduri.");
                storageClass.RuleForEach(c => c.Products).NotEmpty().WithMessage("Un cod e gol.").MaximumLength(60).WithMessage(TooLong);
            });
            RuleFor(layout => layout.StorageClasses).Custom((classes, context) => Unique(classes, c => c.Id, "StorageClasses", id => $"Două clase au același id ({id}).", context));

            RuleFor(layout => layout.Racks.Count).LessThanOrEqualTo(2_000).OverridePropertyName("Racks").WithMessage("Cel mult 2.000 de rafturi.");
            RuleFor(layout => layout).Must(layout => LayoutLocations.Count(layout) <= MaxLocations).OverridePropertyName("Racks")
                .WithMessage("Cel mult 100.000 de locații într-un depozit.");
            RuleForEach(layout => layout.Racks).ChildRules(rack =>
            {
                rack.RuleFor(r => r.Id).NotEmpty().WithMessage("Raftul nu are id.").MaximumLength(40).WithMessage(TooLong);
                rack.RuleFor(r => r.Row).Matches(RowCode()).WithMessage("Codul rândului are 1–4 litere mari sau cifre (A, B2, R01).");
                rack.RuleFor(r => r.Type).Must(Rack.Types.ContainsKey).WithMessage("Felul raftului nu e cunoscut.");
                rack.RuleFor(r => r.Rotation).Must(IsRightAngle).WithMessage("Raftul se rotește doar cu 0, 90, 180 sau 270 de grade.");
                rack.RuleFor(r => r.X).InclusiveBetween(-1_000_000, 2_000_000).WithMessage("Raftul e prea departe de hală.");
                rack.RuleFor(r => r.Z).InclusiveBetween(-1_000_000, 2_000_000).WithMessage("Raftul e prea departe de hală.");
                rack.RuleFor(r => r.Depth).InclusiveBetween(300, 5_000).WithMessage("Adâncimea raftului e între 0,3 și 5 m.");
                rack.RuleFor(r => r.Height).InclusiveBetween(500, 50_000).WithMessage("Înălțimea raftului e între 0,5 și 50 m.");
                rack.RuleFor(r => r.Numbering).Must(n => n is Rack.Forward or Rack.Reverse).WithMessage("Coloana 01 e la început sau la capăt.");
                rack.RuleFor(r => r.Bays.Count).InclusiveBetween(1, 200).OverridePropertyName("Bays").WithMessage("Raftul are între 1 și 200 de coloane.");
                rack.RuleForEach(r => r.Bays).Must(bay => bay.Width is >= 300 and <= 10_000).WithMessage("O coloană are între 0,3 și 10 m.");
                rack.RuleFor(r => r.Levels.Count).InclusiveBetween(1, 30).OverridePropertyName("Levels").WithMessage("Raftul are între 1 și 30 de niveluri.");
                rack.RuleFor(r => r.Levels).Must((r, levels) => Rising(levels, r.Height))
                    .WithMessage("Nivelurile urcă de jos în sus și rămân sub capătul stâlpilor.");
                rack.RuleFor(r => r.MaxLoad).InclusiveBetween(1, 100_000).When(r => r.MaxLoad is not null).WithMessage("Sarcina pe locație e între 1 și 100.000 kg.");
                rack.RuleForEach(r => r.Levels).Must(level => level.MaxLoad is null or (>= 1 and <= 100_000)).WithMessage("Sarcina pe locație e între 1 și 100.000 kg.");
                rack.RuleForEach(r => r.Skip).Must((r, cell) => cell.Column >= 1 && cell.Column <= r.Bays.Count && cell.Level >= 1 && cell.Level <= r.Levels.Count)
                    .WithMessage("O celulă sărită nu e în raft.");
                rack.RuleFor(r => r).Must(r => Location.Rack(r.Row, r.Bays.Count, r.Levels.Count).Code.Length <= 20).OverridePropertyName("Row")
                    .WithMessage("Codul locațiilor iese prea lung.");

                // ce cere fiecare fel de raft
                rack.When(r => r.Type == Rack.Shelf, () =>
                {
                    rack.RuleFor(r => r.Depth).LessThanOrEqualTo(1_500).WithMessage("Polițele au cel mult 1,5 m adâncime.");
                    rack.RuleForEach(r => r.Bays).Must(bay => bay.Width <= 3_000).WithMessage("O coloană de polițe are cel mult 3 m.");
                });
                rack.When(r => r.Type == Rack.Floor, () =>
                {
                    rack.RuleFor(r => r.Levels).Must(levels => levels.Count == 0 || levels[0].Elevation == 0)
                        .WithMessage("La stivuirea la sol, primul nivel e pe podea (0 m).");
                    rack.RuleFor(r => r.Levels.Count).LessThanOrEqualTo(8).OverridePropertyName("Levels")
                        .WithMessage("La stivuirea la sol, cel mult 8 paleți unul peste altul.");
                });
                rack.When(r => r.Type == Rack.Cantilever, () =>
                {
                    rack.RuleFor(r => r.Depth).LessThanOrEqualTo(2_500).WithMessage("Brațele consolei au cel mult 2,5 m.");
                    rack.RuleForEach(r => r.Bays).Must(bay => bay.Width <= 3_000).WithMessage("Stâlpii consolei sunt la cel mult 3 m unul de altul.");
                });
            });
            RuleFor(layout => layout.Racks).Custom((racks, context) =>
            {
                Unique(racks, r => r.Id, "Racks", id => $"Două rafturi au același id ({id}).", context);
                Unique(racks, r => r.Row, "Racks", row => $"Rândul {row} apare de două ori.", context);
            });
            RuleFor(layout => layout).Custom((layout, context) =>
            {
                for (var i = 0; i < layout.Racks.Count; i++)
                {
                    var rack = layout.Racks[i];
                    if (rack.StorageClass is { } id && layout.Class(id) is null)
                    {
                        context.AddFailure($"Racks[{i}].StorageClass", $"Rândul {rack.Row} are o clasă de marfă care nu mai există.");
                    }
                    if (rack.Levels.Any(level => level.StorageClass is { } own && layout.Class(own) is null))
                    {
                        context.AddFailure($"Racks[{i}].Levels", $"Un nivel din rândul {rack.Row} are o clasă de marfă care nu mai există.");
                    }
                }
            });

            RuleFor(layout => layout.Zones.Count).LessThanOrEqualTo(1_000).OverridePropertyName("Zones").WithMessage("Cel mult 1.000 de zone.");
            RuleForEach(layout => layout.Zones).ChildRules(zone =>
            {
                zone.RuleFor(z => z.Id).NotEmpty().WithMessage("Zona nu are id.").MaximumLength(40).WithMessage(TooLong);
                zone.RuleFor(z => z.Kind).Must(Zone.Kinds.ContainsKey).WithMessage("Felul zonei nu e cunoscut.");
                zone.RuleFor(z => z.Name).MaximumLength(60).WithMessage(TooLong);
                zone.RuleFor(z => z.Length).InclusiveBetween(100, 1_000_000).WithMessage("Zona are între 0,1 și 1.000 m.");
                zone.RuleFor(z => z.Width).InclusiveBetween(100, 1_000_000).WithMessage("Zona are între 0,1 și 1.000 m.");
                zone.RuleFor(z => z.X).InclusiveBetween(-1_000_000, 2_000_000).WithMessage("Zona e prea departe de hală.");
                zone.RuleFor(z => z.Z).InclusiveBetween(-1_000_000, 2_000_000).WithMessage("Zona e prea departe de hală.");
            });
            RuleFor(layout => layout.Zones).Custom((zones, context) => Unique(zones, z => z.Id, "Zones", id => $"Două zone au același id ({id}).", context));

            RuleFor(layout => layout.Docks.Count).LessThanOrEqualTo(200).OverridePropertyName("Docks").WithMessage("Cel mult 200 de rampe.");
            RuleForEach(layout => layout.Docks).ChildRules(dock =>
            {
                dock.RuleFor(d => d.Id).NotEmpty().WithMessage("Rampa nu are id.").MaximumLength(40).WithMessage(TooLong);
                dock.RuleFor(d => d.Number).InclusiveBetween(1, 999).WithMessage("Numărul rampei e între 1 și 999.");
                dock.RuleFor(d => d.Wall).Must(Dock.Walls.Contains).WithMessage("Alege peretele: N, S, E sau W.");
                dock.RuleFor(d => d.Width).InclusiveBetween(1_000, 10_000).WithMessage("Ușa rampei are între 1 și 10 m.");
                dock.RuleFor(d => d.Name).MaximumLength(30).WithMessage(TooLong);
                dock.RuleFor(d => d.FloorLabel).MaximumLength(60).WithMessage(TooLong);
            });
            RuleFor(layout => layout.Docks).Custom((docks, context) =>
            {
                Unique(docks, d => d.Id, "Docks", id => $"Două rampe au același id ({id}).", context);
                Unique(docks, d => d.Number.ToString(System.Globalization.CultureInfo.InvariantCulture), "Docks", n => $"Rampa {n} apare de două ori.", context);
            });

            RuleFor(layout => layout.Equipment.Count).LessThanOrEqualTo(5_000).OverridePropertyName("Equipment").WithMessage("Cel mult 5.000 de echipamente.");
            RuleForEach(layout => layout.Equipment).ChildRules(item =>
            {
                item.RuleFor(e => e.Id).NotEmpty().WithMessage("Echipamentul nu are id.").MaximumLength(40).WithMessage(TooLong);
                item.RuleFor(e => e.Kind).Matches(EquipmentKind()).WithMessage("Felul echipamentului nu e valid.");
                item.RuleFor(e => e.Name).MaximumLength(60).WithMessage(TooLong);
                item.RuleFor(e => e.Rotation).InclusiveBetween(0, 359).WithMessage("Rotația e între 0 și 359 de grade.");
                item.RuleFor(e => e.Options).Must(options => options is null || options.Count <= 30).WithMessage("Prea multe opțiuni.");
            });
            RuleFor(layout => layout.Equipment).Custom((items, context) => Unique(items, e => e.Id, "Equipment", id => $"Două echipamente au același id ({id}).", context));

        });

        RuleSet(Placement, () => RuleFor(layout => layout).Custom(Place).When(Complete));
    }

    /// <summary>Structura și așezarea: tot ce se cere la publicare.</summary>
    public Task<ValidationResult> ForPublishAsync(WarehouseLayout layout, CancellationToken cancellationToken = default) =>
        this.ValidateAsync(layout, options => options.IncludeRuleSets("default", Placement), cancellationToken);

    /// <summary>Așezarea pe hală: aici se văd rafturile, zonele și rampele unele față de altele.</summary>
    private static void Place(WarehouseLayout layout, ValidationContext<WarehouseLayout> context)
    {
        var hall = layout.Building.Area;
        var columns = layout.Building.Columns();
        var blocking = layout.Zones.Where(zone => zone.KeepsRacksOut).ToList();
        var racks = layout.Racks;

        for (var i = 0; i < racks.Count; i++)
        {
            var rack = racks[i];
            var field = $"Racks[{i}]";
            var footprint = rack.Footprint;
            if (!footprint.Within(hall))
            {
                context.AddFailure(field, $"Rândul {rack.Row} iese din hală.");
                continue;
            }
            if (rack.Height > layout.Building.Height)
            {
                context.AddFailure(field, $"Rândul {rack.Row} e mai înalt decât hala.");
            }
            for (var j = i + 1; j < racks.Count; j++)
            {
                if (footprint.Overlaps(racks[j].Footprint))
                {
                    context.AddFailure(field, $"Rândul {rack.Row} se suprapune cu rândul {racks[j].Row}.");
                }
            }
            if (columns.Any(footprint.Overlaps))
            {
                context.AddFailure(field, $"Rândul {rack.Row} e peste un stâlp al halei.");
            }
            foreach (var zone in blocking.Where(zone => footprint.Overlaps(zone.Area)))
            {
                context.AddFailure(field, $"Rândul {rack.Row} e peste zona {ZoneName(zone)}.");
            }

            // culoarul din fața raftului: în hală și fără alt raft în el
            var front = rack.Front(layout.Aisle);
            var blocked = racks.Where((other, j) => j != i && front.Overlaps(other.Footprint)).Select(other => other.Row).ToList();
            if (!front.Within(hall))
            {
                context.AddFailure(field, $"În fața rândului {rack.Row} nu încape culoarul de {Meters(layout.Aisle)}: e prea aproape de perete.");
            }
            else if (blocked.Count > 0)
            {
                context.AddFailure(field, $"În fața rândului {rack.Row} nu încape culoarul de {Meters(layout.Aisle)}: e prea aproape de rândul {string.Join(", ", blocked)}.");
            }
        }

        for (var i = 0; i < layout.Zones.Count; i++)
        {
            if (!layout.Zones[i].Area.Within(hall))
            {
                context.AddFailure($"Zones[{i}]", $"Zona {ZoneName(layout.Zones[i])} iese din hală.");
            }
        }

        for (var i = 0; i < layout.Docks.Count; i++)
        {
            var dock = layout.Docks[i];
            var half = dock.Width / 2;
            if (dock.Offset - half < 0 || dock.Offset + half > dock.WallLength(layout.Building))
            {
                context.AddFailure($"Docks[{i}]", $"Ușa rampei {dock.Number} iese din perete.");
            }
            for (var j = i + 1; j < layout.Docks.Count; j++)
            {
                var other = layout.Docks[j];
                if (other.Wall == dock.Wall && Math.Abs(other.Offset - dock.Offset) < half + (other.Width / 2))
                {
                    context.AddFailure($"Docks[{i}]", $"Rampele {dock.Number} și {other.Number} se suprapun.");
                }
            }
        }

        for (var i = 0; i < layout.Equipment.Count; i++)
        {
            var item = layout.Equipment[i];
            if (!new Area(item.X, item.Z, 0, 0).Within(hall))
            {
                context.AddFailure($"Equipment[{i}]", $"Echipamentul {item.Name ?? item.Id} e în afara halei.");
            }
        }
    }

    /// <summary>Documentul are toate părțile (JSON-ul poate aduce null oriunde): altfel celelalte reguli nu se cer.</summary>
    private static bool Complete(WarehouseLayout layout) =>
        layout.Building is not null
        && layout.Racks is not null && layout.Zones is not null && layout.Docks is not null && layout.Equipment is not null && layout.StorageClasses is not null
        && layout.Racks.All(rack => rack is { Id: not null, Row: not null, Type: not null, Numbering: not null, Bays: not null, Levels: not null, Skip: not null }
            && rack.Bays.All(bay => bay is not null) && rack.Levels.All(level => level is not null) && rack.Skip.All(cell => cell is not null))
        && layout.Zones.All(zone => zone is { Id: not null, Kind: not null })
        && layout.Docks.All(dock => dock is { Id: not null, Wall: not null })
        && layout.Equipment.All(item => item is { Id: not null, Kind: not null })
        && layout.StorageClasses.All(c => c is { Id: not null, Name: not null, Color: not null, Mode: not null, Prefixes: not null, Products: not null }
            && c.Prefixes.All(p => p is not null) && c.Products.All(p => p is not null));

    private static bool IsRightAngle(int rotation) => rotation is 0 or 90 or 180 or 270;

    private static bool Rising(IReadOnlyList<RackLevel> levels, int height)
    {
        for (var i = 0; i < levels.Count; i++)
        {
            if (levels[i].Elevation < 0 || levels[i].Elevation > height - 100 || (i > 0 && levels[i].Elevation - levels[i - 1].Elevation < 100))
            {
                return false;
            }
        }

        return true;
    }

    private static void Unique<T>(IReadOnlyList<T> items, Func<T, string> key, string list, Func<string, string> message, ValidationContext<WarehouseLayout> context)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < items.Count; i++)
        {
            var value = key(items[i]);
            if (value.Length > 0 && !seen.Add(value))
            {
                context.AddFailure($"{list}[{i}]", message(value));
            }
        }
    }

    private static string ZoneName(Zone zone) => zone.Name is { Length: > 0 } name ? $"„{name}”" : $"„{zone.Id}”";

    private static string Meters(int mm) => $"{(mm / 1000m).ToString("0.##", Shared.RomanianFormat.Culture)} m";

    [GeneratedRegex("^[A-Z0-9]{1,4}$")]
    private static partial Regex RowCode();

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();

    [GeneratedRegex("^[a-z0-9-]{1,40}$")]
    private static partial Regex EquipmentKind();
}
