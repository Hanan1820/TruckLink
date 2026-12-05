
namespace TruckLink.Support.Providers;

public static class EventServiceProvider
{
    
    
    
    
    
    public static readonly Dictionary<string, string[]> LISTEN = new()
    {
        ["Registered"] = new[] { "SendEmailVerificationNotification" },
    };

    
    public static void Boot(IServiceCollection services) { }

    
    public static bool ShouldDiscoverEvents() => false;
}
