using Logistics.Web.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace Logistics.Web.Tests.Unit;

/// <summary>
/// Interfața în pagini (<c>vite.config.js</c> → <c>wwwroot</c>): după <c>npm run build</c> din
/// manifest; cu <c>Vite:DevServer</c> (cât se lucrează la interfață), de la serverul Vite.
/// </summary>
public sealed class ViteTest : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("logistics-vite-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void AfterABuildThePageGetsTheFilesFromTheManifest()
    {
        Manifest("""
            {
              "main.js": {"file": "assets/main-1.js", "isEntry": true, "imports": ["_shared.js"], "dynamicImports": ["pages/orders.js"]},
              "styles/main.scss": {"file": "assets/main-1.css", "isEntry": true, "assets": [
                "assets/ibm-plex-sans-latin-400-normal-x.woff2",
                "assets/ibm-plex-sans-latin-ext-400-normal-x.woff2",
                "assets/ibm-plex-sans-latin-600-normal-x.woff2",
                "assets/ibm-plex-sans-latin-400-normal-x.woff"
              ]},
              "styles/theme.scss": {"file": "assets/theme-1.css", "isEntry": true},
              "styles/login.scss": {"file": "assets/login-1.css", "isEntry": true},
              "_shared.js": {"file": "assets/shared-1.js", "imports": ["_base.js"], "css": ["assets/shared-1.css", "assets/main-1.css"]},
              "_base.js": {"file": "assets/base-1.js", "imports": ["_shared.js"]},
              "pages/orders.js": {"file": "assets/orders-1.js", "isDynamicEntry": true}
            }
            """);

        Assert.Equal(
            "<link rel=\"preload\" href=\"/logistics/build/assets/ibm-plex-sans-latin-400-normal-x.woff2\" as=\"font\" type=\"font/woff2\" crossorigin>"
            + "<link rel=\"preload\" href=\"/logistics/build/assets/ibm-plex-sans-latin-ext-400-normal-x.woff2\" as=\"font\" type=\"font/woff2\" crossorigin>"
            + "<link rel=\"stylesheet\" href=\"/logistics/build/assets/theme-1.css\">"
            + "<link rel=\"modulepreload\" href=\"/logistics/build/assets/shared-1.js\">"
            + "<link rel=\"modulepreload\" href=\"/logistics/build/assets/base-1.js\">"
            + "<link rel=\"stylesheet\" href=\"/logistics/build/assets/main-1.css\">"
            + "<link rel=\"stylesheet\" href=\"/logistics/build/assets/shared-1.css\">"
            + "<script type=\"module\" src=\"/logistics/build/assets/main-1.js\"></script>",
            new Vite(folder).Tags("/logistics/"));
        Assert.Equal("<link rel=\"stylesheet\" href=\"/logistics/build/assets/theme-1.css\">", new Vite(folder).ThemeTag("/logistics/"));
        Assert.Equal(
            "<link rel=\"stylesheet\" href=\"/logistics/build/assets/theme-1.css\">"
            + "<link rel=\"stylesheet\" href=\"/logistics/build/assets/login-1.css\">",
            new Vite(folder).LoginTags("/logistics/"));
    }

    [Fact]
    public void ANewBuildIsReadAgain()
    {
        var vite = new Vite(folder);
        Manifest("""
            {
              "main.js": {"file": "assets/main-1.js"},
              "styles/main.scss": {"file": "assets/main-1.css"},
              "styles/theme.scss": {"file": "assets/theme-1.css"}
            }
            """);
        Assert.Contains("/build/assets/main-1.js", vite.Tags("/"), StringComparison.Ordinal);
        Assert.Contains("/build/assets/theme-1.css", vite.ThemeTag("/"), StringComparison.Ordinal);

        Manifest("""
            {
              "main.js": {"file": "assets/main-2.js"},
              "styles/main.scss": {"file": "assets/main-2.css"},
              "styles/theme.scss": {"file": "assets/theme-2.css"}
            }
            """);
        File.SetLastWriteTimeUtc(Path.Combine(folder, "build", "manifest.json"), DateTime.UtcNow.AddMinutes(1));
        Assert.Contains("/build/assets/main-2.css", vite.Tags("/"), StringComparison.Ordinal);
        Assert.Contains("/build/assets/theme-2.css", vite.ThemeTag("/"), StringComparison.Ordinal);
        Assert.Contains("/build/assets/main-2.js", vite.Tags("/"), StringComparison.Ordinal);
    }

    [Fact]
    public void WithTheDevServerThePageLoadsFromIt()
    {
        Manifest("""{"main.js": {"file": "assets/main-1.js"}}"""); // un build vechi nu contează

        var theme = "<link rel=\"stylesheet\" href=\"http://localhost:5173/styles/theme.scss?direct\">";
        Assert.Equal(theme, new Vite(folder, "http://localhost:5173/").ThemeTag("/"));
        Assert.Equal(
            theme + "<link rel=\"stylesheet\" href=\"http://localhost:5173/styles/main.scss?direct\">"
            + "<script type=\"module\" src=\"http://localhost:5173/@vite/client\"></script><script type=\"module\" src=\"http://localhost:5173/main.js\"></script>",
            new Vite(folder, "http://localhost:5173/").Tags("/"));
        Assert.Equal(
            theme + "<link rel=\"stylesheet\" href=\"http://localhost:5173/styles/login.scss?direct\">"
            + "<script type=\"module\" src=\"http://localhost:5173/@vite/client\"></script>",
            new Vite(folder, "http://localhost:5173/").LoginTags("/"));
    }

    [Fact]
    public void WithoutABuildThePageCannotBeMade()
    {
        var vite = new Vite(folder);
        Assert.Contains("npm run build", Assert.Throws<InvalidOperationException>(() => vite.Tags("/")).Message, StringComparison.Ordinal);

        Manifest("""{"altceva.js": {"file": "assets/altceva.js"}}""");
        Assert.Contains("main.js", Assert.Throws<InvalidOperationException>(() => vite.Tags("/")).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFilesAreInTheWebRootOfTheApp()
    {
        Assert.Equal(Path.Combine(folder, "www"), Vite.From(new Environment(Path.Combine(folder, "www"), folder), null).WebRoot);
        Assert.Equal(Path.Combine(folder, "wwwroot"), Vite.From(new Environment(null, folder), null).WebRoot); // încă fără wwwroot
    }

    private void Manifest(string json)
    {
        Directory.CreateDirectory(Path.Combine(folder, "build"));
        File.WriteAllText(Path.Combine(folder, "build", "manifest.json"), json);
    }

    private sealed class Environment(string? webRoot, string contentRoot) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = webRoot!;

        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();

        public string ApplicationName { get; set; } = "Logistics.Web";

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();

        public string ContentRootPath { get; set; } = contentRoot;

        public string EnvironmentName { get; set; } = "Testing";
    }
}
