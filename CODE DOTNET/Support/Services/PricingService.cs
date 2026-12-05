
using TruckLink.Data;
using TruckLink.Models;

namespace TruckLink.Support.Services;


public class PriceLine
{
    public Service Service { get; set; } = null!;
    public int Quantity { get; set; }
    public decimal Subtotal { get; set; }
}






public class PricingService
{
    public static readonly Dictionary<string, decimal> TRANSPORT_FEES = new()
    {
        ["Small Pickup"] = 150m,
        ["Medium Truck"] = 350m,
        ["Temp-Controlled"] = 450m,
        ["Large Freight"] = 700m,
    };

    private readonly StorageCalculator _storage;
    private readonly AppDbContext _db;

    public PricingService(StorageCalculator storage, AppDbContext db) { _storage = storage; _db = db; }

    public decimal TransportFee(Service transport, string vehicleType) =>
        Math.Max(TRANSPORT_FEES.GetValueOrDefault(vehicleType, 0m), transport.BasePrice);

    public decimal ValueAddedSubtotal(Service service, int quantity) =>
        Math.Round(service.BasePrice * quantity, 2, MidpointRounding.AwayFromZero);

    
    
    
    public List<PriceLine> Lines(Service transport, string vehicleType, Dictionary<int, int>? valueAdded = null, (DateTime Start, DateTime? End)? storage = null)
    {
        valueAdded ??= new();
        var lines = new List<PriceLine> { new() { Service = transport, Quantity = 1, Subtotal = TransportFee(transport, vehicleType) } };

        var ids = valueAdded.Where(kv => kv.Value != 0).Select(kv => kv.Key).ToList();   
        var services = Service.ScopeOfType(Service.ScopeActive(_db.Services), "Value-Added").Where(s => ids.Contains(s.ServiceId)).ToList();
        foreach (var service in services)
        {
            var qty = valueAdded[service.ServiceId];
            lines.Add(new PriceLine { Service = service, Quantity = qty, Subtotal = ValueAddedSubtotal(service, qty) });
        }

        if (storage != null)
        {
            var premium = Service.ScopeOfType(_db.Services, "Storage").Where(s => s.PricingUnit == "first 7 days").First();   
            lines.Add(new PriceLine { Service = premium, Quantity = 1, Subtotal = premium.BasePrice });
            var quote = _storage.Quote(storage.Value.Start, storage.Value.End);
            if (quote.ExtensionType != null)
                lines.Add(new PriceLine { Service = quote.Service!, Quantity = quote.ExtensionUnits!.Value, Subtotal = quote.Fee });
        }
        return lines;
    }

    public decimal Total(IEnumerable<PriceLine> lines) =>
        Math.Round(lines.Sum(l => l.Subtotal), 2, MidpointRounding.AwayFromZero);
}
