

namespace TruckLink.Support.Providers;

public static class BroadcastServiceProvider
{
    
    
    
    
    
    public static void Boot(IServiceCollection services) { }

    
    public static bool AuthorizeUserChannel(int userId, int id) => userId == id;
}
