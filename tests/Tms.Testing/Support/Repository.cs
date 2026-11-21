namespace Tms.Tests.Support;

/// <summary>Rădăcina repository-ului (unde e Tms.slnx), pentru fișierele comune ale testelor (tests/Support).</summary>
public static class Repository
{
    public static string Root { get; } = Find(AppContext.BaseDirectory);

    private static string Find(string start)
    {
        for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Tms.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException($"Nu găsesc Tms.slnx deasupra lui {start}.");
    }
}
