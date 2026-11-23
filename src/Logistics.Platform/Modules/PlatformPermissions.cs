namespace Logistics.Platform.Modules;

/// <summary>
/// Permisiunile modulului <c>platform</c> (în gazdă, unde sunt și politicile lor) pe care le cer
/// și alte module: aranjarea panoului (Planificare) sau integrarea transportatorilor (Expedieri).
/// </summary>
public static class PlatformPermissions
{
    /// <summary>Schimbarea setărilor este rezervată administratorului.</summary>
    public const string ChangeSettings = "setari.schimba";
}
