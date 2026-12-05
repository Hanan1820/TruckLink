
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using TruckLink.Support.Auth;

namespace TruckLink.Support.Middleware;





public class EnsureAccountIsActive
{
    private readonly RequestDelegate _next;
    public EnsureAccountIsActive(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, AuthManager auth, IConfiguration config, ITempDataDictionaryFactory tempFactory)
    {
        foreach (var guard in Areas.HOMES.Keys)
        {
            var user = auth.User(guard);   
            string? reason;
            if (user != null && (reason = Areas.BlockedReason(guard, user, config)) != null)
            {
                await auth.LogoutAsync(guard);
                context.Session.Clear();   
                
                var temp = tempFactory.GetTempData(context);
                temp["errors.credentials"] = reason;
                temp.Save();
                context.Response.Redirect("/login");
                return;
            }
        }
        await _next(context);
    }
}
