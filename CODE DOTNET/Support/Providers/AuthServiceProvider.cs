
using TruckLink.Models;
using TruckLink.Support.Policies;

namespace TruckLink.Support.Providers;

public static class AuthServiceProvider
{
    
    public static readonly Dictionary<Type, Type> POLICIES = new()
    {
        [typeof(Booking)] = typeof(BookingPolicy),
    };

    
    public static void Boot(IServiceCollection services)
    {
        foreach (var policy in POLICIES.Values) services.AddScoped(policy);

        
        
        var auth = services.AddAuthentication();
        foreach (var guard in Auth.AuthManager.GUARDS)
        {
            auth.AddCookie(guard, o =>
            {
                o.Cookie.Name = "tl_" + guard;
                o.LoginPath = "/login";
                o.ExpireTimeSpan = TimeSpan.FromMinutes(15);
                o.SlidingExpiration = true;
            });
        }
    }
}
