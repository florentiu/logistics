using System.Text;

namespace Logistics.Web.Infrastructure;

/// <summary>Terminalul unei comenzi (<see cref="InstallationCommands"/>): ce scrie și întrebările cu răspuns ascuns.</summary>
public interface ITerminal
{
    TextWriter Output { get; }

    TextWriter Error { get; }

    /// <summary>Un răspuns care nu se vede pe ecran (o parolă).</summary>
    string ReadSecret(string question);
}

/// <summary>Consola: răspunsul ascuns se citește tastă cu tastă, fără ecou.</summary>
public sealed class ConsoleTerminal : ITerminal
{
    public TextWriter Output => Console.Out;

    public TextWriter Error => Console.Error;

    public string ReadSecret(string question)
    {
        Console.Write($"{question}: ");
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? "";
        }

        var text = new StringBuilder();
        while (Console.ReadKey(intercept: true) is var key && key.Key != ConsoleKey.Enter)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                text.Length = Math.Max(0, text.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                text.Append(key.KeyChar);
            }
        }
        Console.WriteLine();

        return text.ToString();
    }
}
