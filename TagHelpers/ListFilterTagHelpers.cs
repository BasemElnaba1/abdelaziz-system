using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace HossamFullAuth.TagHelpers;

// Presentation only: native fields, form submissions and page-specific JS hooks are preserved.
[HtmlTargetElement("div", Attributes = "list-filter-grid")]
public sealed class ListFilterGridTagHelper : TagHelper
{
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.Attributes.RemoveAll("list-filter-grid");
        output.Attributes.SetAttribute("class", "grid grid-cols-1 gap-4 border-b border-slate-100 p-5 sm:grid-cols-2 lg:grid-cols-4");
    }
}

[HtmlTargetElement("section", Attributes = "list-filter-panel")]
[HtmlTargetElement("form", Attributes = "list-filter-panel")]
public sealed class ListFilterPanelTagHelper : TagHelper
{
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.Attributes.RemoveAll("list-filter-panel");
        output.Attributes.SetAttribute("class", "mt-6 overflow-hidden rounded-[20px] border border-[#E5EAF1] bg-white shadow-[0_8px_24px_rgba(15,23,42,0.04)]");
    }
}

[HtmlTargetElement("input", Attributes = "list-filter-field")]
[HtmlTargetElement("select", Attributes = "list-filter-field")]
public sealed class ListFilterFieldTagHelper : TagHelper
{
    [HtmlAttributeName("list-filter-field")]
    public string Label { get; set; } = "";

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.Attributes.SetAttribute("class", output.TagName == "select" ? "select" : "input");
        var label = new TagBuilder("span");
        label.AddCssClass("form-label");
        label.InnerHtml.Append(Label);
        output.PreElement.AppendHtml("<label class=\"form-field min-w-0\">").AppendHtml(label);
        output.PostElement.AppendHtml("</label>");
    }
}

[HtmlTargetElement("div", Attributes = "list-filter-actions")]
public sealed class ListFilterActionsTagHelper : TagHelper
{
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.Attributes.RemoveAll("list-filter-actions");
        output.Attributes.SetAttribute("class", "flex flex-wrap items-end gap-2");
    }
}

[HtmlTargetElement("button", Attributes = "list-filter-button")]
[HtmlTargetElement("a", Attributes = "list-filter-button")]
public sealed class ListFilterButtonTagHelper : TagHelper
{
    [HtmlAttributeName("list-filter-button")]
    public string Style { get; set; } = "clear";

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.Attributes.SetAttribute("class", Style == "submit"
            ? "btn btn-primary no-underline" : "btn btn-outline no-underline");
    }
}
