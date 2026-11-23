namespace Logistics.Loading.Domain;

/// <summary>O încărcătură încărcată: din planul cărei zile, ce (mașina, transportatorul), cât, când și cine.</summary>
public sealed record Loaded(DateOnly PlanDate, string Key, string Title, int Orders, int Parcels, DateTimeOffset At, string By);
