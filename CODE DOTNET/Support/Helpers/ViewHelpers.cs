
using System.Collections;
using System.Dynamic;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace TruckLink.Support.Helpers;


public static class ViewHelpers
{
    
    
    public static bool Truthy(object? v) => v switch
    {
        null => false, bool b => b, string s => s != "" && s != "0", int i => i != 0, long l => l != 0, double d => d != 0, decimal m => m != 0,
        ICollection c => c.Count > 0, IEnumerable e => e.Cast<object>().Any(), _ => true,
    };

    public static bool IsEmpty(object? v) => !Truthy(v);
    public static bool IsSet(object? v) => v != null;
    public static bool IsBool(object? v) => v is bool;
    public static bool IsNumeric(object? v) => v is int or long or double or decimal or float || (v is string s && double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out _));

    
    public static object? At(object? x, object? key)
    {
        if (x == null || key == null) return null;
        if (x is IDictionary<string, object?> d)   
        {
            var ks = Convert.ToString(key)!;
            if (d.TryGetValue(ks, out var v)) return v;
            var alt = d.Keys.FirstOrDefault(k => string.Equals(k, ks, StringComparison.OrdinalIgnoreCase) || string.Equals(k, Pascal(ks), StringComparison.Ordinal));
            return alt != null ? d[alt] : null;
        }
        if (x is IDictionary dict) return dict.Contains(key) ? dict[key] : (key is string ks && dict.Contains(ks) ? dict[ks] : null);
        if (x is string str && key is int si) return si < str.Length ? str[si].ToString() : null;
        if (x is IList list && key is int i) return i >= 0 && i < list.Count ? list[i] : null;
        if (x is IList list2 && int.TryParse(Convert.ToString(key), out var j)) return j >= 0 && j < list2.Count ? list2[j] : null;
                var prop = x.GetType().GetProperty(Pascal(Convert.ToString(key)!), BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
        return prop?.GetValue(x);
    }

    private static string Pascal(string s) => string.Concat(Regex.Split(s, @"[_\W]+").Where(p => p != "").Select(p => char.ToUpperInvariant(p[0]) + p[1..]));

    public static IEnumerable<(dynamic Key, dynamic Value)> Pairs(object? source)
    {
        switch (source)
        {
            case null: yield break;
            case IDictionary d: foreach (DictionaryEntry e in d) yield return (e.Key, e.Value); break;
            case IEnumerable<(string, object?)> t: foreach (var x in t) yield return (x.Item1, x.Item2); break;
            case IEnumerable e: var i = 0; foreach (var x in e) yield return (i++, x); break;
        }
    }

    public static IEnumerable<(dynamic Value, LoopInfo Loop)> WithLoop(object? source)
    {
        var list = (source as IEnumerable)?.Cast<object?>().ToList() ?? new List<object?>();
        for (var i = 0; i < list.Count; i++) yield return (list[i], new LoopInfo(i, list.Count));
    }

    public static IEnumerable<(dynamic Key, dynamic Value, LoopInfo Loop)> PairsWithLoop(object? source)
    {
        var list = Pairs(source).ToList();
        for (var i = 0; i < list.Count; i++) yield return (list[i].Key, list[i].Value, new LoopInfo(i, list.Count));
    }

    
    public static ViewDataDictionary Vd(ViewDataDictionary parent, IDictionary<string, object?> extra)
    {
        var vd = new ViewDataDictionary(parent);
        foreach (var kv in extra) vd[kv.Key] = kv.Value;
        return vd;
    }

    
    public static IHtmlContent Slot(Func<dynamic, IHtmlContent> template) => template(null!);

    
    public static string TlView(object? name)
    {
        var s = Convert.ToString(name) ?? "";
        if (s.StartsWith("~/")) return s;
        if (s.Contains('/')) return "~/Views/" + s + ".cshtml";   
        var parts = s.Split('.');
        string P(string x) => Pascal(x);
        if (parts[0] == "layouts" && parts.Length > 1 && parts[1] == "partials") return "~/Views/Shared/_" + P(parts[2]) + ".cshtml";
        if (parts[0] == "svg") return "~/Views/Svg/" + P(parts[1]) + ".cshtml";
        return "~/Views/" + string.Join("/", parts.Select(P)) + ".cshtml";
    }

    
    public static string Sar(object? amount) => Helpers.Sar(amount);
    public static string Num(object? v, int decimals = 2) => Helpers.Num(v, decimals);
    public static string Ago(object? moment) => Helpers.Ago(moment as DateTime?);
    public static string FilterUrl(object? changes) =>
        throw new NotSupportedException("filter_url() needs the request: use TlPage.request() - see Helpers.FilterUrl(HttpRequest, changes)");   
    public static string E(object? v) => System.Net.WebUtility.HtmlEncode(Convert.ToString(v) ?? "");
    public static string Plural(string word, object? count) => Helpers.Plural(word, Convert.ToInt32(count ?? 0));
    public static string Limit(object? v, int n, string end = "...") { var s = Convert.ToString(v) ?? ""; return s.Length <= n ? s : s[..n].TrimEnd() + end; }
    public static string Ucfirst(object? v) { var s = Convert.ToString(v) ?? ""; return s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..]; }
    public static string Strtolower(object? v) => (Convert.ToString(v) ?? "").ToLowerInvariant();
    public static string MbStrtoupper(object? v) => (Convert.ToString(v) ?? "").ToUpperInvariant();
    public static string Trim(object? v) => (Convert.ToString(v) ?? "").Trim();
    public static string Rtrim(object? v, string chars = " ") => (Convert.ToString(v) ?? "").TrimEnd(chars.ToCharArray());
    public static string Substr(object? v, int start, int? len = null) { var s = Convert.ToString(v) ?? ""; if (start < 0) start = Math.Max(0, s.Length + start); if (start >= s.Length) return ""; return len == null ? s[start..] : s.Substring(start, Math.Min(len.Value, s.Length - start)); }
    public static string StrReplace(object? search, object? replace, object? subject) => (Convert.ToString(subject) ?? "").Replace(Convert.ToString(search) ?? "", Convert.ToString(replace) ?? "");
    public static bool StrEndsWith(object? s, object? end) => (Convert.ToString(s) ?? "").EndsWith(Convert.ToString(end) ?? "", StringComparison.Ordinal);
    public static bool PregMatch(string pattern, object? subject, out dynamic matches)
    {
        var end = pattern.LastIndexOf(pattern[0]);
        var m = Regex.Match(Convert.ToString(subject) ?? "", pattern[1..end]);
        matches = m.Success ? m.Groups.Cast<Group>().Select(g => g.Value).ToList() : new List<string>();   
        return m.Success;
    }
    public static bool PregMatch(string pattern, object? subject) => PregMatch(pattern, subject, out _);
    public static string NumberFormat(object? v, int decimals = 0, string dec = ".", string thousands = ",")
    {
        var d = Math.Round(Convert.ToDecimal(v ?? 0, CultureInfo.InvariantCulture), decimals, MidpointRounding.AwayFromZero);
        var s = d.ToString("#,##0" + (decimals > 0 ? "." + new string('0', decimals) : ""), CultureInfo.InvariantCulture);
        return s.Replace(",", "\u0001").Replace(".", dec).Replace("\u0001", thousands);
    }
    public static double Round(object? v, int decimals = 0) => Math.Round(Convert.ToDouble(v ?? 0, CultureInfo.InvariantCulture), decimals, MidpointRounding.AwayFromZero);
    public static object? Max(params object?[] v) => Flat(v).Select(x => Convert.ToDouble(x, CultureInfo.InvariantCulture)).DefaultIfEmpty(0).Max();
    public static object? Min(params object?[] v) => Flat(v).Select(x => Convert.ToDouble(x, CultureInfo.InvariantCulture)).DefaultIfEmpty(0).Min();
    public static string JsFrom(object? v) => JsonSerializer.Serialize(v);
    public static string JsonEncode(object? v) => JsonSerializer.Serialize(v);
    public static string Cls(object? classes)
    {
        var parts = new List<string>();
        foreach (var (k, v) in Pairs(classes))
            if (k is int) parts.Add(Convert.ToString(v)!); else if (Truthy(v)) parts.Add(Convert.ToString(k)!);
        return string.Join(" ", parts);
    }
    public static IHtmlContent Class(AttributeBag bag, object? classes) => bag.Class(classes);
    public static string L(string key, object? replace = null) => key;

    
    private static IEnumerable<object?> Flat(object?[] v) => v.Length == 1 && v[0] is IEnumerable e && v[0] is not string ? e.Cast<object?>() : v;
    private static IEnumerable<object?> Seq(object? x) => x is IEnumerable e && x is not string ? e.Cast<object?>() : (x == null ? Enumerable.Empty<object?>() : new[] { x });

    public static List<object?> Collect(object? x) => Seq(x).ToList();
    public static int Count(object? x) => x is ICollection c ? c.Count : Seq(x).Count();
    public static string Implode(object? glue, object? pieces = null) => pieces == null ? string.Join("", Seq(glue)) : string.Join(Convert.ToString(glue), Seq(pieces));
    public static string Join(object? x, string glue, string? final = null) { var l = Seq(x).Select(Convert.ToString).ToList(); return final != null && l.Count > 1 ? string.Join(glue, l.Take(l.Count - 1)) + final + l[^1] : string.Join(glue, l); }
    public static string ArrJoin(object? x, string glue, string? final = null) => Join(x, glue, final);
    public static bool InArray(object? needle, object? haystack, bool strict = false) => Seq(haystack).Any(h => Equals(Convert.ToString(h), Convert.ToString(needle)));
    public static bool ArrayKeyExists(object? key, object? arr) => At(arr, key) != null || (arr is IDictionary d && d.Contains(key!));
    public static object? ArraySearch(object? needle, object? arr, bool strict = false) { foreach (var (k, v) in Pairs(arr)) if (Equals(Convert.ToString(v), Convert.ToString(needle))) return k; return false; }
    
    public static void SetAt(object? x, object? key, object? value)
    {
        if (x is IDictionary<string, object?> d) d[Convert.ToString(key)!] = value;
        else if (x is IList<object?> l && key is int i) l[i] = value;
    }
    public static List<object?> ArrayValues(object? x) => Seq(x).ToList();
    public static List<object?> ArrayUnique(object? x) => Seq(x).Distinct().ToList();
    public static object? ArrayFilter(object? x, Func<dynamic, dynamic>? f = null) =>
        x is IDictionary<string, object?> d ? d.Where(kv => f == null ? Truthy(kv.Value) : Truthy(f(kv.Value))).ToDictionary(kv => kv.Key, kv => kv.Value)
        : Seq(x).Where(v => f == null ? Truthy(v) : Truthy(f(v))).ToList();
    public static List<object?> ArrayMap(Func<dynamic, dynamic> f, object? x) => Seq(x).Select(v => (object?)f(v)).ToList();
    public static object? ArrayMerge(params object?[] arrays)
    {
        var merged = new Dictionary<string, object?>();
        foreach (var a in arrays) foreach (var (k, v) in Pairs(a)) merged[Convert.ToString(k)!] = v;
        return merged;
    }
    public static List<object?> ArrayColumn(object? rows, string column) => Seq(rows).Select(r => At(r, column)).ToList();
    public static Dictionary<string, object?> ArrayCombine(object? keys, object? values) =>
        Seq(keys).Zip(Seq(values), (k, v) => (k, v)).ToDictionary(p => Convert.ToString(p.k)!, p => p.v);
    public static List<object?> Range(object? a, object? b) { var s = Convert.ToInt32(a); var e = Convert.ToInt32(b); var l = new List<object?>(); if (s <= e) for (var i = s; i <= e; i++) l.Add(i); else for (var i = s; i >= e; i--) l.Add(i); return l; }

    
    public static object? First(object? x, Func<dynamic, dynamic>? f = null) => f == null ? Seq(x).FirstOrDefault() : Seq(x).FirstOrDefault(v => Truthy(f(v)));
    public static object? FirstWhere(object? x, string key, object? value = null) => Seq(x).FirstOrDefault(v => Equals(Convert.ToString(At(v, key)), Convert.ToString(value)));
    public static bool Any(object? x, Func<dynamic, dynamic>? f = null) => f == null ? Seq(x).Any(Truthy) : Seq(x).Any(v => Truthy(f(v)));
    public static bool Contains(object? x, object? needle) => needle is Func<dynamic, dynamic> f ? Seq(x).Any(v => Truthy(f(v))) : x is string s ? s.Contains(Convert.ToString(needle) ?? "") : Seq(x).Any(v => Equals(Convert.ToString(v), Convert.ToString(needle)));
    public static bool IsNotEmpty(object? x) => Truthy(x);
    public static double Sum(object? x, object? key = null) => Seq(x).Sum(v => Convert.ToDouble((key is Func<dynamic, dynamic> f ? f(v) : key is string k ? At(v, k) : v) ?? 0, CultureInfo.InvariantCulture));
    public static double? Avg(object? x, object? key = null) { var l = Seq(x).ToList(); return l.Count == 0 ? null : Sum(l, key) / l.Count; }
    public static List<object?> Map(object? x, Func<dynamic, dynamic> f) => Seq(x).Select(v => (object?)f(v)).ToList();
    public static Dictionary<string, object?> MapWithKeys(object? x, Func<dynamic, dynamic> f) => Seq(x).Select(v => (IDictionary<string, object?>)f(v)).SelectMany(d => d).ToDictionary(kv => kv.Key, kv => kv.Value);
    public static List<object?> Filter(object? x, Func<dynamic, dynamic>? f = null) => Seq(x).Where(v => f == null ? Truthy(v) : Truthy(f(v))).ToList();
    public static List<object?> Reject(object? x, Func<dynamic, dynamic> f) => Seq(x).Where(v => !Truthy(f(v))).ToList();
    public static List<object?> Where(object? x, string key, object? value = null) => Seq(x).Where(v => Equals(Convert.ToString(At(v, key)), Convert.ToString(value))).ToList();
    public static List<object?> WhereNull(object? x, string key) => Seq(x).Where(v => At(v, key) == null).ToList();
    public static List<object?> Pluck(object? x, string key) => Seq(x).Select(v => At(v, key)).ToList();
    public static List<object?> Values(object? x) => Seq(x).ToList();
    public static List<object?> Keys(object? x) => Pairs(x).Select(p => p.Key).ToList();
    public static Dictionary<string, object?> KeyBy(object? x, string key) => Seq(x).ToDictionary(v => Convert.ToString(At(v, key))!, v => v);
    public static List<object?> Flatten(object? x) => Seq(x).SelectMany(v => v is IEnumerable e && v is not string ? e.Cast<object?>() : new[] { v }).ToList();
    public static Dictionary<string, object?> Combine(object? keys, object? values) => ArrayCombine(keys, values);
    public static object? Only(object? x, params string[] keys) => x is RequestAccessor r ? r.Only(keys) : keys.Where(k => At(x, k) != null).ToDictionary(k => k, k => At(x, k));
    public static object? Get(object? x, object? key, object? dflt = null) => At(x, key) ?? dflt;
    public static object? All(object? x) => x is ErrorBag e ? e.All() : x;
    public static object? Current(object? x) => x;
    public static object? Items(object? x) => x?.GetType().GetProperty("Items") is { } pi ? pi.GetValue(x) : x;
    public static object? Query(object? x, string key, object? dflt = null) => x is RequestAccessor r ? (r.Query(key) ?? dflt) : null;
    public static object? User(object? x) => x is GuardAccessor g ? g.User() : null;
    public static bool Check(object? x) => x is GuardAccessor g && g.Check();
    public static bool Boolean(object? x, string key) => x is RequestAccessor r && Truthy(r.Query(key));
    public static bool IsModel(object? a, object? b) => ReferenceEquals(a, b) || (a != null && b != null && Equals(KeyValue(a), KeyValue(b)) && a.GetType() == b.GetType());
    private static object? KeyValue(object m) => m.GetType().GetProperties().FirstOrDefault(p => p.GetCustomAttributes(typeof(System.ComponentModel.DataAnnotations.KeyAttribute), true).Any())?.GetValue(m);

    
    private static object? P(object? p, string prop) => p?.GetType().GetProperty(prop)?.GetValue(p);
    public static int Total(object? p) => Convert.ToInt32(P(p, "Total") ?? 0);
    public static int CurrentPage(object? p) => Convert.ToInt32(P(p, "CurrentPage") ?? 1);
    public static int LastPage(object? p) => Convert.ToInt32(P(p, "LastPage") ?? 1);
    public static int FirstItem(object? p) => Convert.ToInt32(P(p, "FirstItem") ?? 0);
    public static int LastItem(object? p) => Convert.ToInt32(P(p, "LastItem") ?? 0);
    public static bool HasPages(object? p) => Convert.ToBoolean(P(p, "HasPages") ?? false);
    public static bool OnFirstPage(object? p) => CurrentPage(p) <= 1;
    public static string? PreviousPageUrl(object? p) => CurrentPage(p) > 1 ? PageUrl(p, CurrentPage(p) - 1) : null;
    
    public static string PageUrl(object? p, int page) => "?page=" + page;   

    
    public static string Format(object? date, string phpFormat)
    {
        if (date is not DateTime d) return Convert.ToString(date) ?? "";
        var sb = new StringBuilder();
        foreach (var c in phpFormat)
        {
            sb.Append(c switch
            {
                'd' => d.ToString("dd"), 'D' => d.ToString("ddd", CultureInfo.InvariantCulture), 'j' => d.Day.ToString(), 'l' => d.ToString("dddd", CultureInfo.InvariantCulture),
                'N' => ((int)d.DayOfWeek == 0 ? 7 : (int)d.DayOfWeek).ToString(), 'm' => d.ToString("MM"), 'M' => d.ToString("MMM", CultureInfo.InvariantCulture),
                'n' => d.Month.ToString(), 'F' => d.ToString("MMMM", CultureInfo.InvariantCulture), 'Y' => d.Year.ToString(), 'y' => d.ToString("yy"),
                'H' => d.ToString("HH"), 'G' => d.Hour.ToString(), 'h' => d.ToString("hh"), 'g' => (d.Hour % 12 == 0 ? 12 : d.Hour % 12).ToString(),
                'i' => d.ToString("mm"), 's' => d.ToString("ss"), 'A' => d.Hour < 12 ? "AM" : "PM", 'a' => d.Hour < 12 ? "am" : "pm",
                '\\' => "", _ => c.ToString(),
            });
        }
        return sb.ToString();
    }
    public static string ToDateString(object? d) => d is DateTime t ? t.ToString("yyyy-MM-dd") : "";
    public static DateTime Copy(object? d) => (DateTime)d!;
    public static DateTime StartOfDay(object? d) => ((DateTime)d!).Date;
    public static DateTime AddDays(object? d, object? n) => ((DateTime)d!).AddDays(Convert.ToDouble(n));
    public static DateTime AddHours(object? d, object? n) => ((DateTime)d!).AddHours(Convert.ToDouble(n));
    public static DateTime AddYear(object? d, int n = 1) => ((DateTime)d!).AddYears(n);
    public static bool IsFuture(object? d) => (DateTime)d! > DateTime.Now;
    public static bool IsToday(object? d) => ((DateTime)d!).Date == DateTime.Today;
    public static bool IsSameDay(object? a, object? b) => ((DateTime)a!).Date == ((DateTime)b!).Date;
    public static bool IsSameMonth(object? a, object? b) => ((DateTime)a!).Year == ((DateTime)b!).Year && ((DateTime)a!).Month == ((DateTime)b!).Month;
    public static bool IsSameYear(object? a, object? b) => ((DateTime)a!).Year == ((DateTime)b!).Year;
    public static string DiffForHumans(object? d) => Helpers.Ago(d as DateTime?);
}


public static class Carbon
{
    public static DateTime Parse(object? v) => v is DateTime d ? d : DateTime.Parse(Convert.ToString(v)!, CultureInfo.InvariantCulture);
    public static DateTime Now() => DateTime.Now;
}


public class LoopInfo
{
    public LoopInfo(int index, int count) { Index = index; Count = count; }
    public int Index { get; }
    public int Iteration => Index + 1;
    public int Count { get; }
    public bool First => Index == 0;
    public bool Last => Index == Count - 1;
    public bool Odd => Iteration % 2 == 1;
    public bool Even => !Odd;
    public int Remaining => Count - Iteration;
}


public class AttributeBag
{
    private readonly ViewDataDictionary _vd;
    private static readonly HashSet<string> Props = new();
    public AttributeBag(ViewDataDictionary vd) => _vd = vd;

    
    public override string ToString() => "";

    public IHtmlContent Class(object? classes)
    {
        var existing = Convert.ToString(_vd["class"]);
        var cls = ViewHelpers.Cls(classes);
        return new HtmlString("class=\"" + System.Net.WebUtility.HtmlEncode((cls + " " + existing).Trim()) + "\"");
    }
}
