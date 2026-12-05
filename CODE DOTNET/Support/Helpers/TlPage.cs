
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Localization;
using TruckLink.Support.Auth;

namespace TruckLink.Support.Helpers;






public abstract class TlPage<TModel> : RazorPage<TModel>
{
    private ErrorBag? _errors;
    private IUrlHelper? _urlHelper;

    
    protected IUrlHelper UrlHelper => _urlHelper ??= Context.RequestServices.GetRequiredService<Microsoft.AspNetCore.Mvc.Routing.IUrlHelperFactory>().GetUrlHelper(ViewContext);

    
    public ErrorBag errors => _errors ??= new ErrorBag(ViewData);

    
    public object? old(string key, object? @default = null)
    {
        var old = ViewData["old"] as Dictionary<string, string>;
        return old != null && old.TryGetValue(key, out var v) ? v : @default;
    }

    
    public string route(string name, params object?[] args)
    {
        var values = new RouteValueDictionary();
        if (args.Length == 1 && args[0] is IDictionary<string, object?> d)
            foreach (var kv in d) values[kv.Key] = kv.Value;
        else if (args.Length >= 1)
        {
            
            var idx = 0;
            foreach (var a in args)
            {
                if (a is IDictionary<string, object?> extra) foreach (var kv in extra) values[kv.Key] = kv.Value;
                else values["__positional" + idx++] = KeyOf(a);
            }
        }
        return UrlHelper.RouteUrl(name, ResolvePositional(name, values)) ?? "#";
    }

    private static object? KeyOf(object? model)
    {
        if (model == null) return null;
        var t = model.GetType();
        var key = t.GetProperties().FirstOrDefault(p => p.GetCustomAttributes(typeof(System.ComponentModel.DataAnnotations.KeyAttribute), true).Any());
        return key != null ? key.GetValue(model) : model;   
    }

    private RouteValueDictionary ResolvePositional(string name, RouteValueDictionary values)
    {
        
        var positional = values.Where(kv => kv.Key.StartsWith("__positional")).OrderBy(kv => kv.Key).Select(kv => kv.Value).ToList();
        if (positional.Count == 0) return values;
        var endpoint = ViewContext.HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.Routing.EndpointDataSource>().Endpoints
            .OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>()
            .FirstOrDefault(e => e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.RouteNameMetadata>()?.RouteName == name);
        var names = endpoint?.RoutePattern.Parameters.Select(p => p.Name).ToList() ?? new List<string>();
        var result = new RouteValueDictionary(values.Where(kv => !kv.Key.StartsWith("__positional")).ToDictionary(kv => kv.Key, kv => kv.Value));
        for (var i = 0; i < positional.Count; i++)
            if (i < names.Count) result[names[i]] = positional[i];
        return result;
    }

    
    public string url(string path) => UrlHelper.Content("~/" + path.TrimStart('/'));

    
    public string url() => Context.Request.Path.Value ?? "/";

    
    public string asset(string path) => UrlHelper.Content("~/" + path.TrimStart('/'));

    
    public object? session(string key, object? @default = null)
    {
        if (key == "status") return ViewData["status"];
        if (TempData.TryGetValue(key, out var v)) return v;
        var raw = Context.Session.GetString(key);
        return raw == null ? @default : JsonSerializer.Deserialize<JsonElement>(raw);
    }

    
    public RequestAccessor request() => new(Context.Request);

    public string? request(string key) => Context.Request.Query.TryGetValue(key, out var v) ? v.ToString() : Context.Request.HasFormContentType && Context.Request.Form.TryGetValue(key, out var f) ? f.ToString() : null;

    
    public string? config(string key)
    {
        var cfg = Context.RequestServices.GetRequiredService<IConfiguration>();
        var path = string.Join(":", key.Split('.').Select(ToConfigKey));
        return cfg[path];
    }

    public T? config<T>(string key) => Context.RequestServices.GetRequiredService<IConfiguration>().GetSection(string.Join(":", key.Split('.').Select(ToConfigKey))).Get<T>();

    private static string ToConfigKey(string snake) => string.Concat(snake.Split('_').Select(p => p.Length > 0 ? char.ToUpperInvariant(p[0]) + p[1..] : p));

    
    public GuardAccessor auth(string? guard = null) => new(Context.RequestServices.GetRequiredService<AuthManager>(), guard ?? "customer");

    
    public string csrf_token() => Context.RequestServices.GetRequiredService<Microsoft.AspNetCore.Antiforgery.IAntiforgery>().GetAndStoreTokens(Context).RequestToken ?? "";

    
    public bool can(string ability, object? model)
    {
        var customer = Context.RequestServices.GetRequiredService<AuthManager>().Customer();
        if (customer == null || model is not Models.Booking b) return false;
        var p = Context.RequestServices.GetRequiredService<Policies.BookingPolicy>();
        return ability switch
        {
            "view" => p.View(customer, b) == Policies.PolicyResponse.Allow,
            "cancel" => p.Cancel(customer, b), "update" => p.Update(customer, b), "review" => p.Review(customer, b),
            _ => false,
        };
    }

    
    public string L(string key) => Context.RequestServices.GetService<IStringLocalizerFactory>()?.Create("SharedResource", "TruckLink")[key].Value ?? key;

    public object? app(string name) => Context.RequestServices.GetService(Type.GetType(name) ?? typeof(object));
    public DateTime now() => DateTime.Now;
    public DateTime today() => DateTime.Today;
}


public class RequestAccessor
{
    private readonly Microsoft.AspNetCore.Http.HttpRequest _r;
    public RequestAccessor(Microsoft.AspNetCore.Http.HttpRequest r) => _r = r;
    public string? Query(string key) => _r.Query.TryGetValue(key, out var v) ? v.ToString() : null;
    public Dictionary<string, string?> Only(params string[] keys) => keys.Where(k => _r.Query.ContainsKey(k)).ToDictionary(k => k, k => (string?)_r.Query[k].ToString());
    public string Path => _r.Path.Value ?? "/";
    public bool Is(params string[] patterns) => patterns.Any(p => System.Text.RegularExpressions.Regex.IsMatch(Path.Trim('/'), "^" + System.Text.RegularExpressions.Regex.Escape(p.Trim('/')).Replace("\\*", ".*") + "$"));
}


public class GuardAccessor
{
    private readonly AuthManager _auth; private readonly string _guard;
    public GuardAccessor(AuthManager auth, string guard) { _auth = auth; _guard = guard; }
    public bool Check() => _auth.Check(_guard);
    public Authenticatable? User() => _auth.User(_guard);
}
