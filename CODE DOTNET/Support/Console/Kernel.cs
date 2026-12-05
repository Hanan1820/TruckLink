
using TruckLink.Support.Console.Commands;

namespace TruckLink.Support.Console;





public class Kernel : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<Kernel> _log;

    public Kernel(IServiceScopeFactory scopes, ILogger<Kernel> log) { _scopes = scopes; _log = log; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        
        
        var lastRun = DateTime.MinValue.Date;
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.Now;
            if (now.TimeOfDay >= new TimeSpan(9, 0, 0) && lastRun != now.Date)
            {
                lastRun = now.Date;
                using var scope = _scopes.CreateScope();
                var sent = scope.ServiceProvider.GetRequiredService<StorageRemind>().Handle(days: 2);
                _log.LogInformation("Storage reminders sent: {Sent}", sent);
            }
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }

    
    
}
