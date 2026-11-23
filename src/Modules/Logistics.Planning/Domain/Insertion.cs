namespace Logistics.Planning.Domain;

/// <summary>Unde intră o comandă într-o cursă (poziția între opriri) și câți km adaugă.</summary>
public readonly record struct Insertion(double ExtraKm, int Position);
