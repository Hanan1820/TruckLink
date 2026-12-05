
using Microsoft.AspNetCore.HttpOverrides;

namespace TruckLink.Support.Middleware;





public static class TrustProxies
{
    public static ForwardedHeadersOptions Options() => new()
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedHost | ForwardedHeaders.XForwardedProto,
        
    };
}
