
namespace TruckLink.Support.Middleware;





public class PreventRequestsDuringMaintenance
{
    
    public static readonly string[] Except = Array.Empty<string>();

    private readonly RequestDelegate _next;
    private readonly IWebHostEnvironment _env;

    public PreventRequestsDuringMaintenance(RequestDelegate next, IWebHostEnvironment env) { _next = next; _env = env; }

    public async Task InvokeAsync(HttpContext context)
    {
        var down = File.Exists(Path.Combine(_env.ContentRootPath, "maintenance.flag"));
        if (down && !Except.Any(e => context.Request.Path.Value!.Trim('/') == e.Trim('/')))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await context.Response.WriteAsync("Service Unavailable");
            return;
        }
        await _next(context);
    }
}
