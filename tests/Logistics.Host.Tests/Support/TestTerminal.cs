using Logistics.Host.Infrastructure;


namespace Logistics.Host.Tests.Support;

/// <summary>Terminalul unei comenzi în teste: ce scrie și erorile.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "StringWriter nu ține resurse: Dispose nu are ce elibera.")]
public sealed class TestTerminal : ITerminal
{
    private readonly StringWriter output = new();

    private readonly StringWriter error = new();

    public TextWriter Output => output;

    public TextWriter Error => error;

    /// <summary>Rândurile scrise (fără cele goale).</summary>
    public IReadOnlyList<string> Lines => Split(output);

    public IReadOnlyList<string> Errors => Split(error);

    private static string[] Split(StringWriter writer) =>
        writer.ToString().ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
