using Logistics.Web.Infrastructure;

namespace Logistics.Web.Tests.Support;

/// <summary>Terminalul unei comenzi în teste: ce scrie, erorile, întrebările și răspunsurile date dinainte.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "StringWriter nu ține resurse: Dispose nu are ce elibera.")]
public sealed class TestTerminal(params string[] answers) : ITerminal
{
    private readonly Queue<string> answers = new(answers);

    private readonly StringWriter output = new();

    private readonly StringWriter error = new();

    public TextWriter Output => output;

    public TextWriter Error => error;

    public List<string> Questions { get; } = [];

    /// <summary>Rândurile scrise (fără cele goale).</summary>
    public IReadOnlyList<string> Lines => Split(output);

    public IReadOnlyList<string> Errors => Split(error);

    public string ReadSecret(string question)
    {
        Questions.Add(question);

        return answers.Count > 0 ? answers.Dequeue() : throw new InvalidOperationException($"Comanda a întrebat „{question}”, fără răspuns pregătit.");
    }

    private static string[] Split(StringWriter writer) =>
        writer.ToString().ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
