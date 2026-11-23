using System.Globalization;

namespace Logistics.Platform.Pages;

/// <summary>Ce scriu view-urile des: clasele unui element și orele.</summary>
public static class Css
{
    /// <summary>
    /// Clasele unui element (atributul <c>class</c>): prima mereu, apoi cele cu condiția adevărată,
    /// în ordine.
    /// </summary>
    public static string Classes(string always, params ReadOnlySpan<(string Name, bool On)> optional)
    {
        var classes = new List<string> { always };
        foreach (var (name, on) in optional)
        {
            if (on)
            {
                classes.Add(name);
            }
        }

        return string.Join(' ', classes);
    }
}

public static class Times
{
    extension(DateTimeOffset time)
    {
        /// <summary>Ora (sau data) cum o vede omul, ora României: <c>Format("HH:mm")</c>.</summary>
        public string Format(string pattern) => time.ToString(pattern, CultureInfo.InvariantCulture);
    }
}
