namespace Logistics.Loading.Domain;

/// <summary>Unde e o încărcătură: se mai culege, e gata de încărcat sau a plecat.</summary>
public enum LoadStatus
{
    Picking,
    Ready,
    Loaded,
}

public static class LoadStatusExtensions
{
    extension(LoadStatus status)
    {
        /// <summary>Cheia din API („ready”).</summary>
        public string Value => status switch
        {
            LoadStatus.Picking => "picking",
            LoadStatus.Ready => "ready",
            LoadStatus.Loaded => "loaded",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

        public string Title => status switch
        {
            LoadStatus.Picking => "Se culege",
            LoadStatus.Ready => "Gata de încărcare",
            LoadStatus.Loaded => "Încărcată",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

        /// <summary>Culoarea stării: warning (de așteptat), accent (de făcut acum), success (a plecat).</summary>
        public string Tone => status switch
        {
            LoadStatus.Picking => "warning",
            LoadStatus.Ready => "accent",
            LoadStatus.Loaded => "success",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };
    }
}
