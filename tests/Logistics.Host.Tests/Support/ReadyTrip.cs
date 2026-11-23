using Logistics.Orders.Domain;
using Logistics.Warehouse.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Logistics.Host.Tests.Support;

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
        var numbers = (await database.RowsAsync("SELECT number FROM orders WHERE received_at >= '2026-11-18 00:00:00' ORDER BY received_at LIMIT 2"))
            .Select(r => r!["number"]!.GetValue<string>())
            .ToArray();
        await database.ExecuteAsync(
            """UPDATE orders SET lines = '[{"sku":"SKU-1","name":"Tricouri din bumbac","qty":2}]' WHERE number = ANY(@numbers)""",
            new { numbers });
        var vehicle = await database.ValueAsync<string>("SELECT id FROM vehicles ORDER BY sort LIMIT 1");
        await database.ExecuteAsync("INSERT INTO plans (plan_date, confirmed_at) VALUES ('2026-11-18', '2026-11-18 16:30:00')");
        await database.ExecuteAsync(
            """
            INSERT INTO plan_items (plan_date, order_number, method, vehicle_id, stop, reason) VALUES
                ('2026-11-18', @first, 'flota', @vehicle, 1, ''),
                ('2026-11-18', @second, 'flota', @vehicle, 2, '')
            """,
            new { first = numbers[0], second = numbers[1], vehicle });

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
