namespace Logistics.Host.Infrastructure;

/// <summary>Terminalul unei comenzi (<see cref="InstallationCommands"/>): ce scrie și erorile.</summary>
public interface ITerminal
{
    TextWriter Output { get; }

    TextWriter Error { get; }
}

/// <summary>Consola.</summary>
public sealed class ConsoleTerminal : ITerminal
{
    public TextWriter Output => Console.Out;

    public TextWriter Error => Console.Error;
}
