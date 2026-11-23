using System.Diagnostics;
using Logistics.Infrastructure.Data;
using Logistics.Infrastructure.Warehouse;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Logistics.Web.Tests.Support;

/// <summary>
/// Ce văd testele din bază, în contextele lor și în aplicațiile pornite în teste: salvările (un
/// interceptor EF Core: o salvare refuzată ca de bază, salvări care se întâlnesc înainte să
/// scrie) și cererile de stoc (activitățile „Hold” din <see cref="LogisticsDbContext.Diagnostics"/>).
/// Le folosește <see cref="TestDatabase"/>.
/// </summary>
internal sealed class TestInterceptors
{
    private readonly Lock gate = new();
    private readonly List<Func<DbContext, CancellationToken, ValueTask>> rules = [];
    private readonly Saves saves;
    private int stockHolds;

    public TestInterceptors()
    {
        saves = new Saves(this);
        ActivitySource.AddActivityListener(new ActivityListener
        {
            // după nume: sursa se anunță ascultătorilor din constructorul ei, înainte să fie în câmp
            ShouldListenTo = source => source.Name == LogisticsDbContext.DiagnosticsName,
            Sample = (ref _) => ActivitySamplingResult.AllData,
            ActivityStarted = Started,
        });
    }

    /// <summary>Câte cereri de stoc (<see cref="DbWarehouseRepository.LockAsync"/>) au pornit de la ultima punere pe 0.</summary>
    public int StockHolds
    {
        get => Volatile.Read(ref stockHolds);
        set => Volatile.Write(ref stockHolds, value);
    }

    public void AddTo(DbContextOptionsBuilder options) => options.AddInterceptors(saves);

    public void Clear()
    {
        lock (gate)
        {
            rules.Clear();
        }
    }

    public IDisposable Refuse<TRow>(Func<TRow, bool> when)
        where TRow : class =>
        Add((context, _) =>
        {
            if (Added<TRow>(context).Any(when))
            {
                throw new DbUpdateException($"Refuzat în test: un rând nou {typeof(TRow).Name}.");
            }

            return ValueTask.CompletedTask;
        });

    public IDisposable Meet<TRow>(int count)
        where TRow : class
    {
        var arrived = 0;
        var everyone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        return Add(async (context, cancellationToken) =>
        {
            if (!Added<TRow>(context).Any())
            {
                return;
            }
            if (Interlocked.Increment(ref arrived) >= count)
            {
                everyone.TrySetResult();
            }
            await everyone.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);
        });
    }

    private static IEnumerable<TRow> Added<TRow>(DbContext context)
        where TRow : class =>
        context.ChangeTracker.Entries<TRow>().Where(entry => entry.State == EntityState.Added).Select(entry => entry.Entity);

    private Rule Add(Func<DbContext, CancellationToken, ValueTask> rule)
    {
        lock (gate)
        {
            rules.Add(rule);
        }

        return new Rule(this, rule);
    }

    private async ValueTask ApplyAsync(DbContext? context, CancellationToken cancellationToken)
    {
        if (context is null)
        {
            return;
        }
        Func<DbContext, CancellationToken, ValueTask>[] current;
        lock (gate)
        {
            current = [.. rules];
        }
        foreach (var rule in current)
        {
            await rule(context, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Numără cererile de stoc: blocările cu numele <see cref="DbWarehouseRepository.LockName"/>.</summary>
    private void Started(Activity activity)
    {
        if (activity.GetTagItem(LogisticsDbContext.HoldTag) is string name && name.StartsWith(DbWarehouseRepository.LockName(""), StringComparison.Ordinal))
        {
            Interlocked.Increment(ref stockHolds);
        }
    }

    private sealed class Rule(TestInterceptors owner, Func<DbContext, CancellationToken, ValueTask> rule) : IDisposable
    {
        public void Dispose()
        {
            lock (owner.gate)
            {
                owner.rules.Remove(rule);
            }
        }
    }

    private sealed class Saves(TestInterceptors owner) : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            owner.ApplyAsync(eventData.Context, CancellationToken.None).AsTask().GetAwaiter().GetResult();

            return result;
        }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            await owner.ApplyAsync(eventData.Context, cancellationToken).ConfigureAwait(false);

            return result;
        }
    }
}
