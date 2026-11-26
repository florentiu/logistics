namespace Logistics.Domain.Containers;

/// <summary>Ce s-a cerut nu se poate face: un cod de container greșit, surse alese greșit.</summary>
public sealed class InvalidContainerException(string message) : Exception(message);

/// <summary>Containerul nu e urmărit în aplicație.</summary>
public sealed class ContainerNotFoundException(string message) : Exception(message);
