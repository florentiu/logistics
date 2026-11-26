using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse.Products;

namespace Logistics.Domain.LoadPlans;

/// <summary>
/// Regulile unei simulări de încărcare: numele, spațiul, marfa și unde stă fiecare bucată. La
/// poziții sunt regulile din <c>Assets/app/packing.js</c> (<c>problem</c>), cu aceleași mesaje:
/// pagina le arată cât se mută marfa, serverul nu salvează o așezare care le încalcă.
/// </summary>
public static class LoadPlanRules
{
    /// <summary>Partea din baza unei bucăți care trebuie să stea pe marfa de sub ea (MIN_SUPPORT în packing.js).</summary>
    public const double MinSupport = 0.7;

    /// <summary>Cea mai mare latură a spațiului (mm).</summary>
    public const int MaxSpaceSide = 20_000;

    /// <summary>Cea mai mare sarcină utilă (kg).</summary>
    public const int MaxPayload = 100_000;

    /// <summary>Câte poziții greșite se spun pe nume; despre restul, doar câte sunt.</summary>
    private const int NamedPlacementProblems = 10;

    /// <summary>Ce nu e bun în simulare (mesajele, pentru om); gol dacă se poate salva.</summary>
    public static IReadOnlyList<string> Problems(LoadPlan plan)
    {
        List<string> problems = [];
        if (string.IsNullOrWhiteSpace(plan.Name) || plan.Name.Length > LoadPlan.NameMaxLength)
        {
            problems.Add($"Numele simulării are 1–{LoadPlan.NameMaxLength} de caractere.");
        }
        problems.AddRange(SpaceProblems(plan.Space));
        problems.AddRange(GoodsProblems(plan.Goods));
        if (problems.Count > 0)
        {
            return problems; // pozițiile se judecă doar într-un spațiu bun, cu marfă bună
        }

        problems.AddRange(PlacementProblems(plan));
        if (plan.Space.Payload is { } payload && plan.PlacedWeight > payload)
        {
            problems.Add($"Marfa pusă are {RomanianFormat.Quantity(plan.PlacedWeight)} kg, peste sarcina utilă de {RomanianFormat.Count(payload)} kg.");
        }

        return problems;
    }

    private static IEnumerable<string> SpaceProblems(CargoSpace space)
    {
        if (new[] { space.Length, space.Width, space.Height }.Any(side => side is < 1 or > MaxSpaceSide))
        {
            yield return $"Interiorul are laturile între 1 și {RomanianFormat.Count(MaxSpaceSide)} mm.";
        }
        if (space.Door is { } door && (door.Width < 1 || door.Height < 1 || door.Width > space.Width || door.Height > space.Height))
        {
            yield return "Ușa e cel mult cât interiorul.";
        }
        if (space.Payload is < 1 or > MaxPayload)
        {
            yield return $"Sarcina utilă e între 1 și {RomanianFormat.Count(MaxPayload)} kg, sau goală (nu se știe).";
        }
    }

    private static IEnumerable<string> GoodsProblems(IReadOnlyList<LoadGoods> all)
    {
        foreach (var goods in all)
        {
            var name = string.IsNullOrWhiteSpace(goods.Name) ? "Marfa fără nume" : goods.Name;
            if (string.IsNullOrWhiteSpace(goods.Id) || goods.Id.Length > LoadGoods.IdMaxLength || all.Count(other => other.Id == goods.Id) > 1)
            {
                yield return $"{name}: cheia mărfii lipsește sau se repetă.";
            }
            if (string.IsNullOrWhiteSpace(goods.Name) || goods.Name.Length > LoadPlan.NameMaxLength)
            {
                yield return $"{name}: numele are 1–{LoadPlan.NameMaxLength} de caractere.";
            }
            if (!Enum.IsDefined(goods.Kind))
            {
                yield return $"{name}: e palet sau cutie.";
            }
            if (new[] { goods.Length, goods.Width, goods.Height }.Any(side => side is < 1 or > LoadGoods.MaxSide))
            {
                yield return $"{name}: laturile sunt între 1 și {RomanianFormat.Count(LoadGoods.MaxSide)} mm.";
            }
            if (goods.Weight <= 0 || goods.Weight > LoadGoods.MaxWeight || !Quantities.IsExact(goods.Weight))
            {
                yield return $"{name}: o bucată cântărește între 0,001 și {RomanianFormat.Count((long)LoadGoods.MaxWeight)} kg, cu cel mult {Quantities.Decimals} zecimale.";
            }
            if (goods.Quantity is < 1 or > LoadPlan.MaxUnits)
            {
                yield return $"{name}: cantitatea e între 1 și {RomanianFormat.Count(LoadPlan.MaxUnits)}.";
            }
            if (goods.Product is { } product && (product.Length == 0 || product.Length > ProductSheet.CodeMaxLength || goods.Kind != GoodsKind.Pallet))
            {
                yield return $"{name}: un produs din fișe e un palet, cu codul lui.";
            }
        }
        if (all.Sum(goods => (long)goods.Quantity) > LoadPlan.MaxUnits)
        {
            yield return $"O simulare are cel mult {RomanianFormat.Count(LoadPlan.MaxUnits)} de bucăți.";
        }
    }

    private static IEnumerable<string> PlacementProblems(LoadPlan plan)
    {
        var goods = plan.Goods.ToDictionary(g => g.Id);
        foreach (var unknown in plan.Placements.Select(p => p.Goods).Where(id => !goods.ContainsKey(id)).Distinct())
        {
            yield return $"O poziție e a unei mărfi care nu e în simulare ({unknown}).";
        }
        foreach (var (id, count) in plan.Placements.GroupBy(p => p.Goods).Select(g => (g.Key, g.Count())))
        {
            if (goods.TryGetValue(id, out var g) && count > g.Quantity)
            {
                yield return $"{g.Name}: {RomanianFormat.Count(count)} de poziții, dar doar {RomanianFormat.Count(g.Quantity)} bucăți.";
            }
        }

        List<Box> boxes = [.. plan.Placements.Where(p => goods.ContainsKey(p.Goods)).Select(p => Box.Of(p, goods[p.Goods]))];
        var wrong = boxes.Select(box => (box, problem: Problem(plan.Space, boxes, box))).Where(entry => entry.problem is not null).ToList();
        foreach (var (box, problem) in wrong.Take(NamedPlacementProblems))
        {
            yield return $"{box.Goods.Name}: {problem}.";
        }
        if (wrong.Count > NamedPlacementProblems)
        {
            yield return $"Încă {RomanianFormat.Count(wrong.Count - NamedPlacementProblems)} poziții nu respectă regulile.";
        }
    }

    /// <summary>Ce nu e bine la poziția unei bucăți printre celelalte, sau null (ca <c>problem</c> din packing.js).</summary>
    private static string? Problem(CargoSpace space, IReadOnlyList<Box> all, Box box)
    {
        if (box.X < 0 || box.Y < 0 || box.Z < 0 || box.X + box.L > space.Length || box.Y + box.H > space.Height || box.Z + box.W > space.Width)
        {
            return "iese din spațiu";
        }
        if (space.Door is { } door && (box.W > door.Width || box.H > door.Height))
        {
            return "nu trece prin ușă";
        }
        if (all.Any(other => !ReferenceEquals(other, box) && Overlaps(other, box)))
        {
            return "se suprapune cu altă marfă";
        }
        if (box.Y == 0)
        {
            return null;
        }
        if (!box.Goods.Stackable)
        {
            return "nu se stivuiește";
        }
        var below = all.Where(other => !ReferenceEquals(other, box) && other.Y + other.H == box.Y && OverlapsFloor(other, box)).ToList();
        if (below.Any(other => !other.Goods.Stackable))
        {
            return "sub el e marfă care nu se stivuiește";
        }

        return below.Sum(other => FloorOverlap(other, box)) >= MinSupport * box.L * box.W ? null : "nu stă pe destulă marfă";
    }

    private static bool Overlaps(Box a, Box b) => OverlapsFloor(a, b) && a.Y < b.Y + b.H && b.Y < a.Y + a.H;

    private static bool OverlapsFloor(Box a, Box b) => a.X < b.X + b.L && b.X < a.X + a.L && a.Z < b.Z + b.W && b.Z < a.Z + a.W;

    private static double FloorOverlap(Box a, Box b) =>
        (double)(Math.Min(a.X + a.L, b.X + b.L) - Math.Max(a.X, b.X)) * (Math.Min(a.Z + a.W, b.Z + b.W) - Math.Max(a.Z, b.Z));

    /// <summary>O bucată pusă: colțul, laturile cum stă (L pe lungime, W pe lățime) și marfa ei.</summary>
    private sealed record Box(int X, int Y, int Z, int L, int W, int H, LoadGoods Goods)
    {
        public static Box Of(Placement placement, LoadGoods goods) => placement.Turned
            ? new(placement.X, placement.Y, placement.Z, goods.Width, goods.Length, goods.Height, goods)
            : new(placement.X, placement.Y, placement.Z, goods.Length, goods.Width, goods.Height, goods);
    }
}
