namespace Logistics.Domain.Containers;

/// <summary>O sursă folosită: cheia ei și câte containere noi primește pe lună (null = fără limită).</summary>
public sealed record SourceChoice(string Source, int? MonthlyLimit);

/// <summary>Sursele folosite, în ordinea în care se încearcă pentru un container nou.</summary>
public sealed record ContainerSettings(IReadOnlyList<SourceChoice> Sources)
{
    /// <summary>Cea mai mare limită lunară care se poate pune.</summary>
    public const int MaxMonthlyLimit = 100_000;

    public static ContainerSettings None { get; } = new([]);

    /// <summary>Numele cheii API a sursei în <see cref="Shared.ISecrets"/>.</summary>
    public static string SecretName(string source) => $"containers.{source}.apiKey";
}

/// <summary>Unde se păstrează alegerea surselor (fără chei: ele sunt în <see cref="Shared.ISecrets"/>).</summary>
public interface IContainerSettings
{
    /// <summary>Alegerea salvată, sau <see cref="ContainerSettings.None"/>.</summary>
    Task<ContainerSettings> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(ContainerSettings settings, CancellationToken cancellationToken = default);
}
