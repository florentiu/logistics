using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace Logistics.Platform.Pages;

/// <summary>Redă o pictogramă decorativă din sprite-ul Tabler al aplicației.</summary>
[HtmlTargetElement("app-icon", Attributes = "name")]
public sealed class IconTagHelper(IUrlHelperFactory urls) : TagHelper
{
    public string Name { get; set; } = "";

    [HtmlAttributeNotBound]
    [ViewContext]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "svg";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.AddClass("icon", HtmlEncoder.Default);
        output.Attributes.SetAttribute("viewBox", "0 0 24 24");
        output.Attributes.SetAttribute("aria-hidden", "true");
        output.Attributes.SetAttribute("focusable", "false");

        var symbol = new TagBuilder("use");
        symbol.Attributes["href"] = $"{urls.GetUrlHelper(ViewContext).Content("~/icons/tabler.svg")}#{Name}";
        output.Content.SetHtmlContent(symbol);
    }
}
