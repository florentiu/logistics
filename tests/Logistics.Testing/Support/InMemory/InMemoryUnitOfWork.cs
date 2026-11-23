using Logistics.Domain.Shared;

namespace Logistics.Tests.Support.InMemory;

/// <summary>
/// Unitatea de lucru în memorie: pașii rulează pe loc. Repository-urile din memorie nu au
/// tranzacții, deci nu e nimic de anulat. Că un caz de utilizare se salvează tot sau deloc se
/// testează pe PostgreSQL (în Logistics.Web.Tests: <c>UnitOfWorkTest</c>, <c>AllOrNothingTest</c>).
/// </summary>
public sealed class InMemoryUnitOfWork : IUnitOfWork
{
    public Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default) => work();
}
