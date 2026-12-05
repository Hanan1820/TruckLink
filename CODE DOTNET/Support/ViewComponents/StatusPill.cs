
using Microsoft.AspNetCore.Mvc;

namespace TruckLink.Support.ViewComponents;







public class StatusPill : ViewComponent
{
    
    public static readonly Dictionary<string, string> TONES = new()
    {
        ["Pending"] = "p-pend", ["Payment Pending"] = "p-pend", ["Maintenance"] = "p-pend",
        ["Accepted"] = "p-ok", ["Completed"] = "p-ok", ["Paid"] = "p-ok", ["Available"] = "p-ok",
        ["Assigned"] = "p-ok", ["Reserved"] = "p-ok", ["Measured"] = "p-ok", 
        ["Rejected"] = "p-rej", ["Failed"] = "p-rej", ["Out of Service"] = "p-rej",
        ["Picked Up"] = "p-info", ["In Transit"] = "p-info", ["In Storage"] = "p-info",
        ["Out for Delivery"] = "p-info", ["On Job"] = "p-info", ["Free Period"] = "p-info",
        ["Measuring"] = "p-info", ["Measuring…"] = "p-info",
        ["Cancelled"] = "p-neu", ["Refunded"] = "p-neu", ["Queued"] = "p-neu",
        ["Extended"] = "p-dark",
        
        
        ["Active"] = "p-ok", ["On Leave"] = "p-pend", ["Suspended"] = "p-pend",
        ["Inactive"] = "p-rej", ["Blocked"] = "p-rej",
    };

    public string Tone { get; private set; } = "p-neu";

    public static string ToneFor(string? value) => value != null && TONES.TryGetValue(value, out var t) ? t : "p-neu";

    public IViewComponentResult Invoke(string? value = null, string? icon = null, string? label = null, string? @class = null, string? style = null)
    {
        Tone = ToneFor(value);
        return View("~/Views/Shared/Components/StatusPill/Default.cshtml", new StatusPillModel(value, icon, Tone, label, @class, style));
    }
}

public record StatusPillModel(string? Value, string? Icon, string Tone, string? Label, string? Class, string? Style);
