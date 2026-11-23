using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace Logistics.Platform.Pages;

/// <summary>
/// Interfața (JS, SCSS, fonturile din <c>Assets/</c>), făcută de Vite (<c>vite.config.js</c>), în
/// pagini, după ghidul Vite pentru integrarea cu un backend. Implicit se folosește ce a făcut
/// <c>npm run build</c>: manifestul din <c>wwwroot/build/manifest.json</c> spune ce fișiere are
/// intrarea, iar ele se servesc din <c>/build</c>, ca orice fișier din <c>wwwroot</c>. Cât se
/// lucrează la interfață, cu <c>Vite__DevServer=http://localhost:5173</c>, paginile iau
/// scripturile de la serverul Vite pornit cu <c>npm run dev</c>.
/// </summary>
public sealed class Vite(string webRoot, string? devServer = null)
{
    /// <summary>Adresa serverului Vite (<c>npm run dev</c>), de exemplu <c>http://localhost:5173</c>.</summary>
    public const string DevServerSetting = "Vite:DevServer";

    /// <summary>Intrarea JavaScript a interfeței (<c>Assets/main.js</c>).</summary>
    public const string Entry = "main.js";

    /// <summary>Stylesheet-ul paginilor aplicației.</summary>
    public const string MainStyleEntry = "styles/main.scss";

    /// <summary>Stylesheet-ul comun cu variabilele temei.</summary>
    public const string ThemeEntry = "styles/theme.scss";

    /// <summary>Stilurile paginii de autentificare.</summary>
    public const string LoginEntry = "styles/login.scss";

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private readonly Lock gate = new();
    private (DateTime WrittenAt, Dictionary<string, Chunk> Chunks)? manifest;

    /// <summary>Din <c>wwwroot</c>-ul aplicației (chiar dacă încă nu există: fără build), sau de la serverul Vite.</summary>
    public static Vite From(IWebHostEnvironment environment, string? devServer) =>
        new(environment.WebRootPath is { Length: > 0 } webRoot ? webRoot : Path.Combine(environment.ContentRootPath, "wwwroot"), devServer);

    /// <summary>Folderul cu <c>build/</c> (<c>wwwroot</c>).</summary>
    public string WebRoot { get; } = webRoot;

    private string ManifestFile => Path.Combine(WebRoot, "build", "manifest.json");

    /// <summary>
    /// Etichetele din <c>&lt;head&gt;</c>: stilurile și scriptul intrării. <paramref name="root"/>
    /// e adresa aplicației („/”), pentru fișierele din <c>/build</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Fără server Vite, nu s-a făcut <c>npm run build</c>.</exception>
    public string Tags(string root)
    {
        if (DevServer() is { } server)
        {
            return DevStylesheet(server, ThemeEntry) + DevStylesheet(server, MainStyleEntry)
                + Script($"{server}/@vite/client") + Script($"{server}/{Entry}");
        }

        var chunks = Manifest();
        var entry = RequireEntry(chunks, Entry);
        var mainStyle = RequireEntry(chunks, MainStyleEntry);
        var build = BuildPath(root);
        var imports = new List<Chunk>();
        Collect(entry, chunks, imports);
        var tags = new StringBuilder();
        foreach (var font in mainStyle.Assets.Where(IsBodyFont))
        {
            tags.Append(CultureInfo.InvariantCulture, $"<link rel=\"preload\" href=\"{Encode(build + font)}\" as=\"font\" type=\"font/woff2\" crossorigin>");
        }
        tags.Append(Stylesheet(build + RequireEntry(chunks, ThemeEntry).File));
        foreach (var chunk in imports)
        {
            tags.Append(CultureInfo.InvariantCulture, $"<link rel=\"modulepreload\" href=\"{Encode(build + chunk.File)}\">");
        }
        foreach (var css in new[] { entry }.Concat(imports).SelectMany(c => c.Css).Prepend(mainStyle.File).Distinct())
        {
            tags.Append(Stylesheet(build + css));
        }

        return tags.Append(Script(build + entry.File)).ToString();
    }

    /// <summary>Tema și stilurile paginii de autentificare.</summary>
    public string LoginTags(string root)
    {
        if (DevServer() is { } server)
        {
            return DevStylesheet(server, ThemeEntry) + DevStylesheet(server, LoginEntry) + Script($"{server}/@vite/client");
        }

        var chunks = Manifest();
        var build = BuildPath(root);

        return Stylesheet(build + RequireEntry(chunks, ThemeEntry).File) + Stylesheet(build + RequireEntry(chunks, LoginEntry).File);
    }

    /// <summary>Doar stylesheet-ul temei, pentru paginile de tipărit.</summary>
    public string ThemeTag(string root) => DevServer() is { } server
        ? DevStylesheet(server, ThemeEntry)
        : Stylesheet(BuildPath(root) + RequireEntry(Manifest(), ThemeEntry).File);

    private string? DevServer() => string.IsNullOrWhiteSpace(devServer) ? null : devServer.Trim().TrimEnd('/');

    private Chunk RequireEntry(Dictionary<string, Chunk> chunks, string name) => chunks.TryGetValue(name, out var entry)
        ? entry
        : throw new InvalidOperationException($"Manifestul Vite ({ManifestFile}) nu are intrarea {name}: rulează npm run build.");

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

    private static string Stylesheet(string href) => $"<link rel=\"stylesheet\" href=\"{Encode(href)}\">";

    private static string DevStylesheet(string server, string entry) => Stylesheet($"{server}/{entry}?direct");

    // Greutatea regular, pentru textul de bază, cu și fără diacritice.
    private static bool IsBodyFont(string file)
    {
        var name = Path.GetFileName(file);

        return name.EndsWith(".woff2", StringComparison.Ordinal) &&
            (name.StartsWith("ibm-plex-sans-latin-400-normal-", StringComparison.Ordinal) ||
             name.StartsWith("ibm-plex-sans-latin-ext-400-normal-", StringComparison.Ordinal));
    }

    private static string BuildPath(string root) => root.TrimEnd('/') + "/build/";

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    /// <summary>Un fișier din manifest: scriptul, stilurile lui și ce importă (cheile din manifest).</summary>
    private sealed class Chunk
    {
        public string File { get; init; } = "";

        public IReadOnlyList<string> Css { get; init; } = [];

        public IReadOnlyList<string> Assets { get; init; } = [];

        public IReadOnlyList<string> Imports { get; init; } = [];
    }
}
