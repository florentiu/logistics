using Logistics.Domain.Orders;
using Logistics.Domain.Shared;
using Logistics.Domain.Warehouse;
using Logistics.Infrastructure.Planning;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Web.Tests.Support;

/// <summary>
/// O mașină gata de încărcare, pe baza de test: planul din 18.11 confirmat, cu o cursă a primei
/// mașini din datele fixe și două comenzi pe ea, fiecare cu 2 bucăți de SKU-1, culese (marfa e
/// în zona de expediere). Pe raft trebuie să fie întâi cel puțin 4 bucăți de SKU-1.
/// </summary>
public static class ReadyTrip
{
    /// <summary>Ziua planului.</summary>
    public static readonly DateOnly Day = new(2026, 11, 18);

    /// <returns>Cheia încărcăturii (<c>flota:{mașina}</c>).</returns>
    public static async Task<string> PrepareAsync(TestDatabase database, TestApp app)
    {
        await database.LoadFixtureAsync();
        var start = RomanianClock.At(Day.ToDateTime(TimeOnly.MinValue));
        var numbers = await database.QueryAsync(db => db.Orders.Where(o => o.ReceivedAt >= start).OrderBy(o => o.ReceivedAt).Take(2).Select(o => o.Number).ToArrayAsync());
        await database.ChangeAsync(db => db.Orders
            .Where(o => numbers.Contains(o.Number))
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.Lines, """[{"sku":"SKU-1","name":"Tricouri din bumbac","qty":2}]""")));
        var vehicle = await database.QueryAsync(db => db.Vehicles.OrderBy(v => v.Sort).Select(v => v.Id).FirstAsync());
        await database.ChangeAsync(db =>
        {
            db.Plans.Add(new PlanRow { PlanDate = Day, ConfirmedAt = RomanianClock.At(new DateTime(2026, 11, 18, 16, 30, 0)) });
            db.PlanItems.AddRange(
                new PlanItemRow { PlanDate = Day, Position = 1, OrderNumber = numbers[0], Method = "flota", VehicleId = vehicle, Stop = 1, Reason = "" },
                new PlanItemRow { PlanDate = Day, Position = 2, OrderNumber = numbers[1], Method = "flota", VehicleId = vehicle, Stop = 2, Reason = "" });

            return Task.CompletedTask;
        });

        await using var scope = app.Services.CreateAsyncScope();
        var orders = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
        var picking = scope.ServiceProvider.GetRequiredService<PickingService>();
        foreach (var number in numbers)
        {
            var order = await orders.FindAsync(number) ?? throw new InvalidOperationException($"Lipsește comanda {number}.");
            await picking.PickAsync((await picking.PrepareAsync(order)).Id!.Value);
        }

        return $"flota:{vehicle}";
    }
}
