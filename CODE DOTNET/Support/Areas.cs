
using TruckLink.Models;
using TruckLink.Support.Auth;

namespace TruckLink.Support;





public static class Areas
{
    public static readonly Dictionary<string, string> HOMES = new()
    {
        ["admin"] = "admin/bookings",
        ["staff"] = "staff/jobs",
        ["customer"] = "customer/bookings",
    };

    
    public static string Home(string guard) => "/" + HOMES[guard];

    
    public static string? Current(AuthManager auth)
    {
        foreach (var guard in HOMES.Keys)
            if (auth.Check(guard)) return guard;
        return null;
    }

    
    public static string? BlockedReason(string guard, Authenticatable user, IConfiguration config)
    {
        if (guard == "customer" && user is Customer c && c.AccountStatus != "Active")
            return "This account is " + c.AccountStatus.ToLowerInvariant() + ". Please contact TruckLink support on " + config["TruckLink:SupportPhone"] + ".";
        if (guard == "staff" && user is Staff s && s.StaffStatus == "Inactive")
            return "This staff account is inactive. Please contact your operations admin.";
        return null;
    }
}
