
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;

namespace TruckLink.Support.ViewComponents;






public class Avatar : ViewComponent
{
    public string Initials { get; private set; } = "";

    
    
    
    
    public static string InitialsOf(string? first, string? last)
    {
        var family = Regex.Replace((last ?? "").Trim(), @"^(al|el)[\s-]+", "", RegexOptions.IgnoreCase);
        var f = (first ?? "").Trim();
        return ((f.Length > 0 ? f[..1] : "") + (family.Length > 0 ? family[..1] : "")).ToUpperInvariant();
    }

    public IViewComponentResult Invoke(string? first = null, string? last = null, bool sm = false, string? href = null, bool button = false,
        string? @class = null, string? style = null)
    {
        Initials = InitialsOf(first, last);
        return View("~/Views/Shared/Components/Avatar/Default.cshtml", new AvatarModel(Initials, sm, href, button, @class, style));
    }
}

public record AvatarModel(string Initials, bool Sm, string? Href, bool Button, string? Class, string? Style);
