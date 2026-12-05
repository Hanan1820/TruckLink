
using System.Security.Cryptography;
using System.Text;

namespace TruckLink.Support.Middleware;





public class ValidateSignature
{
    
    public static readonly string[] Except = Array.Empty<string>();

    private readonly RequestDelegate _next;
    private readonly IConfiguration _config;

    public ValidateSignature(RequestDelegate next, IConfiguration config) { _next = next; _config = config; }

    public async Task InvokeAsync(HttpContext context)
    {
        var query = context.Request.Query.Where(q => q.Key != "signature" && !Except.Contains(q.Key))
            .OrderBy(q => q.Key, StringComparer.Ordinal).Select(q => q.Key + "=" + q.Value);
        var url = context.Request.Scheme + "://" + context.Request.Host + context.Request.Path + "?" + string.Join("&", query);
        using var h = new HMACSHA256(Encoding.UTF8.GetBytes(_config["App:Key"] ?? ""));
        var expected = Convert.ToHexString(h.ComputeHash(Encoding.UTF8.GetBytes(url))).ToLowerInvariant();
        if (context.Request.Query["signature"] != expected)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;   
            return;
        }
        await _next(context);
    }
}
