namespace Tms.Web.Infrastructure;

/// <summary>
/// Fișierul cu logo-ul firmei, în <c>{Tms:StoragePath}/uploads</c> (implicit <c>storage/</c>,
/// lângă aplicație), ca în <c>storage/app/uploads</c> din Laravel. Un singur logo: cel nou îl
/// înlocuiește pe cel vechi.
/// </summary>
public sealed class LogoFiles(IConfiguration configuration, IWebHostEnvironment environment)
{
    public const string StorageSetting = "Tms:StoragePath";

    private const string Name = "logo-firma";

    private string Folder => Path.Combine(configuration[StorageSetting] ?? Path.Combine(environment.ContentRootPath, "storage"), "uploads");

    /// <summary>Pune imaginea în locul logo-ului vechi; întoarce numele fișierului.</summary>
    public async Task<string> StoreAsync(Stream image, string extension, CancellationToken cancellationToken = default)
    {
        Delete();
        Directory.CreateDirectory(Folder);
        var name = $"{Name}.{extension}";
        await using var file = File.Create(Path.Combine(Folder, name));
        await image.CopyToAsync(file, cancellationToken).ConfigureAwait(false);

        return name;
    }

    public void Delete()
    {
        if (Directory.Exists(Folder))
        {
            foreach (var old in Directory.EnumerateFiles(Folder, $"{Name}.*"))
            {
                File.Delete(old);
            }
        }
    }

    /// <summary>Calea fișierului salvat sub numele dat, dacă există (numele fără foldere, ca basename).</summary>
    public string? PathOf(string file)
    {
        var path = Path.Combine(Folder, Path.GetFileName(file));

        return file.Length > 0 && File.Exists(path) ? path : null;
    }
}
