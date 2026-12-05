
using System.Globalization;
using System.Web;
using Microsoft.AspNetCore.Http;

namespace TruckLink.Support.Helpers;


public static class Helpers
{
    
    
    
    
    public static string Sar(object? amount)
    {
        var value = Math.Round(ToDecimal(amount), 2, MidpointRounding.AwayFromZero);
        return value.ToString(Math.Floor(value) == value ? "#,##0" : "#,##0.00", CultureInfo.InvariantCulture);
    }

    
    public static string Ago(DateTime? moment)
    {
        if (moment == null) return "";
        var minutes = (int)Math.Max(0, Math.Floor((DateTime.Now - moment.Value).TotalSeconds / 60));
        if (minutes < 1) return "just now";
        if (minutes < 60) return minutes + " min ago";
        if (minutes < 24 * 60) return (minutes / 60) + " h ago";
        if (minutes < 7 * 24 * 60) return (minutes / (24 * 60)) + " d ago";
        return moment.Value.ToString("dd MMM", CultureInfo.InvariantCulture);
    }

    
    
    
    
    public static string Num(object? value, int decimals = 2)
    {
        var text = Math.Round(ToDecimal(value), decimals, MidpointRounding.AwayFromZero)
            .ToString("#,##0." + new string('0', decimals), CultureInfo.InvariantCulture);
        return text.Contains('.') ? text.TrimEnd('0').TrimEnd('.') : text;
    }

    
    
    
    
    public static string FilterUrl(HttpRequest request, IDictionary<string, string?> changes)
    {
        var query = HttpUtility.ParseQueryString(request.QueryString.Value ?? "");
        var merged = query.AllKeys.Where(k => k != null && k != "page" && k != "delete")
            .ToDictionary(k => k!, k => (string?)query[k]);
        foreach (var (k, v) in changes) merged[k] = v;
        var pairs = merged.Where(kv => !string.IsNullOrEmpty(kv.Value))
            .Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value!)}");
        var qs = string.Join("&", pairs);
        return request.Path.Value + (qs.Length > 0 ? "?" + qs : "");
    }

    
    public static string Plural(string word, int count)
    {
        if (count == 1) return word;
        if (word.EndsWith("y", StringComparison.Ordinal) && word.Length > 1 && !"aeiou".Contains(word[^2])) return word[..^1] + "ies";
        return word + "s";
    }

    private static decimal ToDecimal(object? v) => v switch
    {
        null => 0m,
        decimal d => d,
        string s => decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var r) ? r : 0m,
        _ => Convert.ToDecimal(v, CultureInfo.InvariantCulture),
    };
}
