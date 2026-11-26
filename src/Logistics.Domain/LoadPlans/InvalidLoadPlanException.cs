namespace Logistics.Domain.LoadPlans;

/// <summary>Simularea nu se poate salva: <see cref="Problems"/>, tot ce nu e bun în ea (<see cref="LoadPlanRules"/>).</summary>
public sealed class InvalidLoadPlanException(string message, IReadOnlyList<string> problems) : Exception(message)
{
    public IReadOnlyList<string> Problems { get; } = problems;
}

/// <summary>Simularea nu există (sau a fost ștearsă).</summary>
public sealed class LoadPlanNotFoundException(string message) : Exception(message);
