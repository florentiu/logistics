using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting.Internal;
using Tms.Web.Infrastructure;

namespace Tms.Web.Tests.Unit;

/// <summary>
/// Interfața în pagini (ca <c>@vite</c> din Laravel): după <c>npm run build</c> din manifest,
/// cât rulează <c>npm run dev</c> de la serverul Vite.
/// </summary>
public sealed class ViteTest : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("tms-vite-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void AfterABuildThePageGetsTheFilesFromTheManifest()
    {
        Manifest("""
            {
              "src/main.js": {"file": "assets/main-1.js", "isEntry": true, "imports": ["_shared.js"], "css": ["assets/main-1.css"], "dynamicImports": ["src/pages/orders.js"]},
              "_shared.js": {"file": "assets/shared-1.js", "imports": ["_base.js"], "css": ["assets/shared-1.css", "assets/main-1.css"]},
              "_base.js": {"file": "assets/base-1.js", "imports": ["_shared.js"]},
              "src/pages/orders.js": {"file": "assets/orders-1.js", "isDynamicEntry": true}
            }
            """);

        Assert.Equal(
            "<link rel=\"modulepreload\" href=\"/tms/build/assets/shared-1.js\">"
            + "<link rel=\"modulepreload\" href=\"/tms/build/assets/base-1.js\">"
            + "<link rel=\"stylesheet\" href=\"/tms/build/assets/main-1.css\">"
            + "<link rel=\"stylesheet\" href=\"/tms/build/assets/shared-1.css\">"
            + "<script type=\"module\" src=\"/tms/build/assets/main-1.js\"></script>",
            new Vite(folder).Tags("/tms/"));
    }

    [Fact]
    public void ANewBuildIsReadAgain()
    {
        var vite = new Vite(folder);
        Manifest("""{"src/main.js": {"file": "assets/main-1.js"}}""");
        Assert.Equal("<script type=\"module\" src=\"/build/assets/main-1.js\"></script>", vite.Tags("/"));

        Manifest("""{"src/main.js": {"file": "assets/main-2.js"}}""");
        File.SetLastWriteTimeUtc(Path.Combine(folder, "build", "manifest.json"), DateTime.UtcNow.AddMinutes(1));
        Assert.Equal("<script type=\"module\" src=\"/build/assets/main-2.js\"></script>", vite.Tags("/"));
    }

    [Fact]
    public void WhileTheDevServerRunsThePageLoadsFromIt()
    {
        Manifest("""{"src/main.js": {"file": "assets/main-1.js"}}"""); // un build vechi nu contează
        File.WriteAllText(Path.Combine(folder, "hot"), "http://[::1]:5173/\n");

        Assert.Equal(
            "<script type=\"module\" src=\"http://[::1]:5173/@vite/client\"></script><script type=\"module\" src=\"http://[::1]:5173/src/main.js\"></script>",
            new Vite(folder).Tags("/"));
    }

    [Fact]
    public void WithoutABuildThePageCannotBeMade()
    {
        var vite = new Vite(folder);
        Assert.Contains("npm run build", Assert.Throws<InvalidOperationException>(() => vite.Tags("/")).Message, StringComparison.Ordinal);
        Assert.Null(vite.BuildFiles()); // nici fișiere de servit

        Manifest("""{"src/altceva.js": {"file": "assets/altceva.js"}}""");
        Assert.Contains("src/main.js", Assert.Throws<InvalidOperationException>(() => vite.Tags("/")).Message, StringComparison.Ordinal);
        Assert.Equal("/build", vite.BuildFiles()!.RequestPath);
    }

    [Fact]
    public void TheFolderIsRelativeToTheAppAndWwwrootByDefault()
    {
        var app = new HostingEnvironment { ContentRootPath = Path.Combine(folder, "src", "Tms.Web") };

        Assert.Equal(Path.Combine(folder, "public"), Vite.From(Settings("../../public"), app).Public);
        Assert.Equal(Path.Combine(folder, "src", "Tms.Web", "wwwroot"), Vite.From(Settings(null), app).Public);
    }

    private void Manifest(string json)
    {
        Directory.CreateDirectory(Path.Combine(folder, "build"));
        File.WriteAllText(Path.Combine(folder, "build", "manifest.json"), json);
    }

    private static IConfiguration Settings(string? folder) =>
        new ConfigurationBuilder().AddInMemoryCollection(folder is null ? [] : new Dictionary<string, string?> { [Vite.Setting] = folder }).Build();
}
