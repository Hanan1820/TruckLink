
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using TruckLink.Data;
using TruckLink.Models;

namespace TruckLink.Support.Auth;







public class AuthManager
{
    public static readonly string[] GUARDS = { "customer", "staff", "admin" };
    private readonly IHttpContextAccessor _http;
    private readonly AppDbContext _db;
    private readonly Dictionary<string, Authenticatable?> _cache = new();

    public AuthManager(IHttpContextAccessor http, AppDbContext db)
    {
        _http = http;
        _db = db;
    }

    private HttpContext Ctx => _http.HttpContext!;

    
    public bool Check(string guard) => User(guard) != null;

    
    public Authenticatable? User(string guard)
    {
        if (_cache.TryGetValue(guard, out var cached)) return cached;
        Authenticatable? user = null;
        var result = Ctx.AuthenticateAsync(guard).GetAwaiter().GetResult();
        var idClaim = result.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (result.Succeeded && int.TryParse(idClaim, out var id))
        {
            user = guard switch
            {
                "customer" => _db.Customers.Find(id),
                "staff" => _db.Staff.Find(id),
                "admin" => _db.Admins.Find(id),
                _ => null,
            };
        }
        return _cache[guard] = user;
    }

    public Customer? Customer() => (Customer?)User("customer");
    public Staff? Staff() => (Staff?)User("staff");
    public Admin? Admin() => (Admin?)User("admin");

    
    public async Task LoginAsync(string guard, Authenticatable user, bool remember = false)
    {
        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, user.AuthIdentifier.ToString()) }, guard);
        await Ctx.SignInAsync(guard, new ClaimsPrincipal(identity), new AuthenticationProperties
        {
            IsPersistent = remember,
            ExpiresUtc = remember ? DateTimeOffset.UtcNow.AddMinutes(43200) : null,   
        });
        _cache[guard] = user;
    }

    
    public async Task LogoutAsync(string guard)
    {
        await Ctx.SignOutAsync(guard);
        _cache[guard] = null;
    }
}
