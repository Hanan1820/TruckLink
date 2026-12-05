
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc;
using TruckLink.Support.Auth;

namespace TruckLink.Support.Middleware;





public class Authenticate : IAuthorizationFilter
{
    private readonly string _guard;
    private readonly AuthManager _auth;

    public Authenticate(string guard, AuthManager auth) { _guard = guard; _auth = auth; }

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (_auth.Check(_guard)) return;
        
        var expectsJson = context.HttpContext.Request.Headers.Accept.ToString().Contains("json");
        context.Result = expectsJson ? new UnauthorizedResult() : new RedirectToRouteResult("login", null);
    }
}
