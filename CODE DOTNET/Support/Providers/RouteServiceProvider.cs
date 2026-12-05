
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace TruckLink.Support.Providers;

public static class RouteServiceProvider
{
    
    public const string HOME = "/home";

    
    public static void Boot(IServiceCollection services)
    {
        
        services.AddRateLimiter(o => o.AddPolicy("api", http =>
            RateLimitPartition.GetFixedWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "anon",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) })));

        
        
    }
}
