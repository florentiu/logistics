using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.FileProviders;

namespace Tms.Web.Infrastructure;

/// <summary>
/// Interfața (JS, SCSS, fonturile), făcută de Vite, în pagini (în Laravel: <c>@vite('src/main.js')</c>).
/// Cât rulează <c>npm run dev</c>, fișierul <c>hot</c> are adresa serverului Vite, iar paginile
/// iau scripturile de acolo. Altfel se folosește ce a făcut <c>npm run build</c>: manifestul din
/// <c>build/manifest.json</c> spune ce fișiere are intrarea, iar ele se servesc din <c>/build</c>.
/// </summary>
/// <remarks>
/// Folderul cu <c>hot</c> și <c>build/</c> e <c>Tms:Vite:Public</c> (relativ la aplicație), implicit
/// <c>wwwroot</c>. Cât mai e Laravel, Vite scrie în <c>public/</c> din rădăcina proiectului, așa că
/// local setarea e <c>../../public</c>.
/// </remarks>
public sealed class Vite(string publicFolder)
{
    public const string Setting = "Tms:Vite:Public";

    /// <summary>Intrarea interfeței: tot JS-ul și stilurile pornesc de aici.</summary>
    public const string Entry = "src/main.js";

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private readonly Lock gate = new();
    private (DateTime WrittenAt, Dictionary<string, Chunk> Chunks)? manifest;

    /// <summary>Folderul din <see cref="Setting"/>, relativ la aplicație; fără setare, <c>wwwroot</c>.</summary>
    public static Vite From(IConfiguration configuration, IHostEnvironment environment) =>
        new(Path.GetFullPath(configuration[Setting] is { Length: > 0 } folder ? folder : "wwwroot", environment.ContentRootPath));

    /// <summary>Folderul cu <c>hot</c> și <c>build/</c>.</summary>
    public string Public { get; } = publicFolder;

    public string BuildDirectory => Path.Combine(Public, "build");

    private string HotFile => Path.Combine(Public, "hot");

    private string ManifestFile => Path.Combine(BuildDirectory, "manifest.json");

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

    /// <summary>Fișierele din <c>build/</c>, la <c>/build</c> (fonturile, scripturile, stilurile); fără build, nimic.</summary>
    public StaticFileOptions? BuildFiles() => Directory.Exists(BuildDirectory)
        ? new StaticFileOptions { FileProvider = new PhysicalFileProvider(BuildDirectory), RequestPath = "/build" }
        : null;

    // ce importă intrarea, fiecare o dată, în ordine (ca modulepreload din Laravel)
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
