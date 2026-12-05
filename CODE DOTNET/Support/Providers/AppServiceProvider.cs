
using TruckLink.Data;
using TruckLink.Support.Auth;
using TruckLink.Support.Console.Commands;
using TruckLink.Support.Helpers;
using TruckLink.Support.Mail;
using TruckLink.Support.Services;
using TruckLink.Support.ViewComposers;

namespace TruckLink.Support.Providers;

public static class AppServiceProvider
{
    
    public static void Register(IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<AuthManager>();
        services.AddScoped<SessionStore>();
        services.AddSingleton<Mailer>();
        services.AddScoped<OneTimePassword>();
        services.AddSingleton<Microsoft.AspNetCore.Identity.IPasswordHasher<object>, Support.Auth.BcryptPasswordHasher>();   
        services.AddSingleton<Support.Helpers.RateLimiter>();
        services.AddMemoryCache();
        services.AddScoped<DbSeeder>();

        
        services.AddScoped<BookingAcceptance>();
        services.AddScoped<BookingDraft>();
        services.AddScoped<BookingQueue>();
        services.AddScoped<BookingRejection>();
        services.AddScoped<BookingSubmission>();
        services.AddScoped<BookingUpdate>();
        services.AddScoped<Chat>();
        services.AddScoped<CrewPlanner>();
        services.AddScoped<JobWorkflow>();
        services.AddScoped<MeasurementService>();
        services.AddScoped<Notifier>();
        services.AddScoped<PaymentLedger>();
        services.AddScoped<PricingService>();
        services.AddScoped<ReportBuilder>();
        services.AddScoped<StorageCalculator>();
        services.AddScoped<StorageChange>();
        services.AddScoped<VehicleRecommender>();
        services.AddScoped<WarehouseKeeping>();

        services.AddScoped<StorageRemind>();                  
        services.AddHostedService<Support.Console.Kernel>();  
    }

    
    public static void Boot(IServiceCollection services)
    {
        services.AddScoped<AdminShellComposer>();
        services.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(o => o.Filters.AddService<AdminShellComposer>());
    }
}
