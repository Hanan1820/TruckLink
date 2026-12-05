
using Microsoft.AspNetCore.HttpOverrides;

namespace TruckLink.Support.Middleware;











public static class Kernel
{
    
    public static void UseGlobalMiddleware(WebApplication app)
    {
        
        app.UseForwardedHeaders(TrustProxies.Options());                    
        app.UseCors();                                                      
        app.UseMiddleware<PreventRequestsDuringMaintenance>();              
        
        
    }

    
    public static void UseWebGroup(WebApplication app)
    {
        app.UseMiddleware<EncryptCookies>();   
        app.UseSession();                      
        
    }
}
