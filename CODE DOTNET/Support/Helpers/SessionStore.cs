
using System.Text.Json;

namespace TruckLink.Support.Helpers;






public class SessionStore
{
    private readonly IHttpContextAccessor _http;
    public SessionStore(IHttpContextAccessor http) => _http = http;
    private ISession S => _http.HttpContext!.Session;

    
    public T? Get<T>(string key, T? @default = default)
    {
        var parts = key.Split('.', 2);
        var raw = S.GetString(parts[0]);
        if (raw == null) return @default;
        if (parts.Length == 1) return JsonSerializer.Deserialize<T>(raw);
        using var doc = JsonDocument.Parse(raw);
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty(parts[1], out var el) || el.ValueKind == JsonValueKind.Null)
            return @default;
        return el.Deserialize<T>();
    }

    
    public void Put(string key, object? value)
    {
        var parts = key.Split('.', 2);
        if (parts.Length == 1) { S.SetString(key, JsonSerializer.Serialize(value)); return; }
        var dict = Get<Dictionary<string, object?>>(parts[0]) ?? new();
        dict[parts[1]] = value;
        S.SetString(parts[0], JsonSerializer.Serialize(dict));
    }

    
    public bool Has(string key) => Get<JsonElement?>(key) is { ValueKind: not JsonValueKind.Null };

    
    public void Forget(string key) => S.Remove(key);

    
    public void Invalidate() => S.Clear();

    
    public T? Pull<T>(string key) { var v = Get<T>(key); Forget(key); return v; }
}
