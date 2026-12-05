
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using TruckLink.Support.Auth;

namespace TruckLink.Support.Middleware;






public class RedirectIfAuthenticated : IActionFilter
{
    private readonly string[] _guards;
    private readonly AuthManager _auth;

    public RedirectIfAuthenticated(AuthManager auth) : this(Array.Empty<string>(), auth) { }

    public RedirectIfAuthenticated(string[] guards, AuthManager auth)
    {
        _guards = guards.Length == 0 ? Areas.HOMES.Keys.ToArray() : guards;   
        _auth = auth;
    }

    public void OnActionExecuting(ActionExecutingContext context)
    {
        foreach (var guard in _guards)
        {
            if (_auth.Check(guard))
            {
                context.Result = new RedirectResult(Areas.Home(guard));
                return;
            }
        }
    }

    public void OnActionExecuted(ActionExecutedContext context) { }
}
