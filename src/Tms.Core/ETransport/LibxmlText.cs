using System.Text;
using System.Xml.Linq;

namespace Tms.ETransport;

/// <summary>
/// XML-ul scris exact ca de libxml (DOMDocument din PHP, cu formatOutput): declarația UTF-8,
/// indentare de două spații, elementele goale ca <c>&lt;x a="1"/&gt;</c>, atributele escapate
/// la fel. Așa fișierele trimise la ANAF sunt aceleași ca înainte de migrare. XmlWriter din .NET
/// scrie <c>&lt;x /&gt;</c> (cu spațiu) și escapează altfel liniile noi.
/// </summary>
/// <remarks>Doar pentru declarații: elemente cu atribute, fără text și fără prefixe.</remarks>
internal static class LibxmlText
{
    public static string Write(XElement root)
    {
        var text = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        Element(text, root, 0, root.Name.NamespaceName);

        return text.ToString();
    }

    private static void Element(StringBuilder text, XElement element, int depth, string? declare)
    {
        text.Append(' ', depth * 2).Append('<').Append(element.Name.LocalName);
        if (!string.IsNullOrEmpty(declare))
        {
            Attribute(text, "xmlns", declare);
        }
        foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
        {
            Attribute(text, attribute.Name.LocalName, attribute.Value);
        }
        if (!element.HasElements)
        {
            text.Append("/>\n");
            return;
        }
        text.Append(">\n");
        foreach (var child in element.Elements())
        {
            Element(text, child, depth + 1, null);
        }
        text.Append(' ', depth * 2).Append("</").Append(element.Name.LocalName).Append(">\n");
    }

    private static void Attribute(StringBuilder text, string name, string value)
    {
        text.Append(' ').Append(name).Append("=\"");
        foreach (var c in value)
        {
            _ = c switch
            {
                '&' => text.Append("&amp;"),
                '<' => text.Append("&lt;"),
                '>' => text.Append("&gt;"),
                '"' => text.Append("&quot;"),
                '\n' => text.Append("&#10;"),
                '\r' => text.Append("&#13;"),
                '\t' => text.Append("&#9;"),
                _ => text.Append(c),
            };
        }
        text.Append('"');
    }
}
