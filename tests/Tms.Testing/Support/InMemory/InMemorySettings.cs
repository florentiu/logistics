using System.Text.Json.Nodes;
using Tms.Settings;

namespace Tms.Tests.Support.InMemory;

/// <summary>Setările salvate, în memorie (o copie, ca din bază: ce se schimbă după salvare nu ajunge aici).</summary>
public sealed class InMemorySettings : ISettingsRepository
{
    private JsonObject saved = [];

    public Task<JsonObject> LoadAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(saved.DeepClone().AsObject());

    public Task SaveAsync(JsonObject settings, CancellationToken cancellationToken = default)
    {
        saved = settings.DeepClone().AsObject();

        return Task.CompletedTask;
    }

    public Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        saved = [];

        return Task.CompletedTask;
    }
}
