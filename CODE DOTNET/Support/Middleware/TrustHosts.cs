
namespace TruckLink.Support.Middleware;





public class TrustHosts
{
    
    public static string[] Hosts(IConfiguration config)
    {
        var host = new Uri(config["App:Url"] ?? "http://localhost").Host;
        return new[] { "^(.+\\.)?" + System.Text.RegularExpressions.Regex.Escape(host) + "$" };
    }
}
