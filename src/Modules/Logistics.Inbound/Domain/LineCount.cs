namespace Logistics.Inbound.Domain;

/// <summary>Ce s-a numărat la recepție pentru un produs: cât a venit și cât din asta e deteriorat.</summary>
public readonly record struct LineCount(decimal Received, decimal Damaged);
