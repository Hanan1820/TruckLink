
using TruckLink.Data;
using TruckLink.Models;

namespace TruckLink.Support.Services;


public class StorageQuote
{
    public DateTime FreePeriodEnd { get; set; }
    public int BillableDays { get; set; }
    public string? ExtensionType { get; set; }
    public int? ExtensionUnits { get; set; }
    public decimal? UnitPrice { get; set; }
    public decimal Fee { get; set; }
    public Service? Service { get; set; }
    
    public decimal Paid { get; set; }
}






public class StorageCalculator
{
    public const int FREE_DAYS = 7;

    
    public static readonly List<KeyValuePair<string, int>> UNIT_DAYS = new()
    {
        new("Daily", 1), new("Weekly", 7), new("Monthly", 30),
    };

    private readonly AppDbContext _db;
    public StorageCalculator(AppDbContext db) => _db = db;

    public DateTime FreePeriodEnd(DateTime start) => start.Date.AddDays(FREE_DAYS);

    
    public int BillableDays(DateTime start, DateTime? end)
    {
        if (end == null) return 0;
        return Math.Max(0, (int)(end.Value.Date - FreePeriodEnd(start)).TotalDays);
    }

    public StorageQuote Quote(DateTime start, DateTime? end)
    {
        var days = BillableDays(start, end);
        var quote = new StorageQuote { FreePeriodEnd = FreePeriodEnd(start), BillableDays = days, Fee = 0m };
        if (days == 0) return quote;

        
        foreach (var (type, unitDays) in UNIT_DAYS)
        {
            var service = Service.ScopeStorageExtension(_db.Services, type).Where(s => s.IsActive).FirstOrDefault();   
            if (service == null) continue;
            var units = (int)Math.Ceiling(days / (double)unitDays);
            var fee = Math.Round(units * service.BasePrice, 2, MidpointRounding.AwayFromZero);
            if (quote.ExtensionType == null || fee < quote.Fee)
            {
                quote.ExtensionType = type; quote.ExtensionUnits = units; quote.UnitPrice = service.BasePrice;
                quote.Fee = fee; quote.Service = service;
            }
        }
        return quote;
    }
}
