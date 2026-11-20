using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Tms.Web.Infrastructure;

/// <summary>
/// Interfața (JS, SCSS, fonturile din <c>Assets/</c>), făcută de Vite (<c>vite.config.js</c>), în
/// pagini. Cât rulează <c>npm run dev</c>, fișierul <c>wwwroot/hot</c> are adresa serverului Vite,
/// iar paginile iau scripturile de acolo. Altfel se folosește ce a făcut <c>npm run build</c>:
/// manifestul din <c>wwwroot/build/manifest.json</c> spune ce fișiere are intrarea, iar ele se
/// servesc din <c>/build</c>, ca orice fișier din <c>wwwroot</c>.
/// </summary>
public sealed class Vite(string webRoot)
{
    /// <summary>Intrarea interfeței (<c>Assets/main.js</c>): tot JS-ul și stilurile pornesc de aici.</summary>
    public const string Entry = "main.js";

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private readonly Lock gate = new();
    private (DateTime WrittenAt, Dictionary<string, Chunk> Chunks)? manifest;

    /// <summary>Din <c>wwwroot</c>-ul aplicației (chiar dacă încă nu există: fără build).</summary>
    public static Vite From(IWebHostEnvironment environment) =>
        new(environment.WebRootPath is { Length: > 0 } webRoot ? webRoot : Path.Combine(environment.ContentRootPath, "wwwroot"));

    /// <summary>Folderul cu <c>hot</c> și <c>build/</c> (<c>wwwroot</c>).</summary>
    public string WebRoot { get; } = webRoot;

    private string HotFile => Path.Combine(WebRoot, "hot");

    private string ManifestFile => Path.Combine(WebRoot, "build", "manifest.json");

    /// <summary>
    /// Etichetele din <c>&lt;head&gt;</c>: stilurile și scriptul intrării. <paramref name="root"/>
    /// e adresa aplicației („/”), pentru fișierele din <c>/build</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Nu rulează <c>npm run dev</c> și nici nu s-a făcut <c>npm run build</c>.</exception>
    public string Tags(string root)
    {
        if (File.Exists(HotFile))
        {
            var server = File.ReadAllText(HotFile).Trim().TrimEnd('/');

            return Script($"{server}/@vite/client") + Script($"{server}/{Entry}");
        }

        var chunks = Manifest();
        if (!chunks.TryGetValue(Entry, out var entry))
        {
            throw new InvalidOperationException($"Manifestul Vite ({ManifestFile}) nu are intrarea {Entry}: rulează npm run build.");
        }

        var build = root.TrimEnd('/') + "/build/";
        var imports = new List<Chunk>();
        Collect(entry, chunks, imports);
        var tags = new StringBuilder();
        foreach (var chunk in imports)
        {
            tags.Append(CultureInfo.InvariantCulture, $"<link rel=\"modulepreload\" href=\"{Encode(build + chunk.File)}\">");
        }
        foreach (var css in new[] { entry }.Concat(imports).SelectMany(c => c.Css).Distinct())
        {
            tags.Append(CultureInfo.InvariantCulture, $"<link rel=\"stylesheet\" href=\"{Encode(build + css)}\">");
        }

        return tags.Append(Script(build + entry.File)).ToString();
    }

    // ce importă intrarea, fiecare o dată, în ordine (modulepreload)
    private static void Collect(Chunk chunk, Dictionary<string, Chunk> chunks, List<Chunk> found)
    {
        foreach (var name in chunk.Imports)
        {
            if (chunks.TryGetValue(name, out var imported) && !found.Contains(imported))
            {
                found.Add(imported);
                Collect(imported, chunks, found);
            }
        }
    }

    // manifestul se citește din nou doar după un build nou
    private Dictionary<string, Chunk> Manifest()
    {
        if (!File.Exists(ManifestFile))
        {
            throw new InvalidOperationException($"Lipsește manifestul Vite ({ManifestFile}): rulează npm run build (sau npm run dev).");
        }

        var writtenAt = File.GetLastWriteTimeUtc(ManifestFile);
        lock (gate)
        {
            if (manifest is not { } cached || cached.WrittenAt != writtenAt)
            {
                var chunks = JsonSerializer.Deserialize<Dictionary<string, Chunk>>(File.ReadAllText(ManifestFile), Json) ?? [];
                manifest = cached = (writtenAt, chunks);
            }

            return cached.Chunks;
        }
    }

    private static string Script(string src) => $"<script type=\"module\" src=\"{Encode(src)}\"></script>";

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    /// <summary>Un fișier din manifest: scriptul, stilurile lui și ce importă (cheile din manifest).</summary>
    private sealed class Chunk
    {
        public string File { get; init; } = "";

        public IReadOnlyList<string> Css { get; init; } = [];

        public IReadOnlyList<string> Imports { get; init; } = [];
    }
}
