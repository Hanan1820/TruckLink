
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace TruckLink.Support.Helpers;


public class ErrorBag
{
    private readonly Dictionary<string, string[]> _errors;
    private readonly string _bag;
    private readonly string _active;

    public ErrorBag(ViewDataDictionary viewData)
    {
        _errors = viewData["errors"] as Dictionary<string, string[]> ?? new();
        _active = viewData["errorBag"] as string ?? "default";
        _bag = "default";
    }

    private ErrorBag(Dictionary<string, string[]> errors, string active, string bag) { _errors = errors; _active = active; _bag = bag; }

    
    private Dictionary<string, string[]> Mine => _bag == _active ? _errors : new();

    public bool Any() => Mine.Count > 0;
    public bool Has(string key) => Matching(key).Any();
    public bool HasAny(params string[] keys) => keys.Any(Has);
    public bool HasAny(IEnumerable<object> keys) => keys.Any(k => Has(Convert.ToString(k)!));
    public string? First(string? key = null) => key == null ? All().FirstOrDefault() : Matching(key).SelectMany(kv => kv.Value).FirstOrDefault();
    public List<string> All() => Mine.Values.SelectMany(v => v).ToList();
    public int Count() => All().Count;
    public ErrorBag GetBag(string name) => new(_errors, _active, name);

    
    private IEnumerable<KeyValuePair<string, string[]>> Matching(string key)
    {
        if (!key.Contains('*')) return Mine.Where(kv => kv.Key == key);
        var prefix = key[..key.IndexOf('*')];
        return Mine.Where(kv => kv.Key.StartsWith(prefix));
    }
}
