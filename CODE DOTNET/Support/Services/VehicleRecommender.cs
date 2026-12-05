
using TruckLink.Data;
using TruckLink.Models;

namespace TruckLink.Support.Services;


public class Recommendation
{
    public string Type { get; set; } = "";
    public double Volume { get; set; }
    public double Weight { get; set; }
    public bool NeedsTemperature { get; set; }
    public int LoadPercent { get; set; }
    public double? Capacity { get; set; }
}






public class VehicleRecommender
{
    
    public static readonly string[] SIZE_ORDER = { "Small Pickup", "Medium Truck", "Large Freight" };

    private readonly AppDbContext _db;
    private Dictionary<string, (double Capacity, double MaxWeight)>? _capacities;

    public VehicleRecommender(AppDbContext db) => _db = db;

    
    public Dictionary<string, (double Capacity, double MaxWeight)> Capacities() =>
        _capacities ??= _db.Vehicles.Where(v => v.VehicleStatus != "Out of Service")
            .GroupBy(v => v.VehicleType)
            .Select(g => new { Type = g.Key, Capacity = g.Max(v => v.CapacityVolumeM3), MaxWeight = g.Max(v => v.MaxWeightKg) })
            .ToDictionary(r => r.Type, r => ((double)r.Capacity, (double)r.MaxWeight));

    public string Recommend(double volume, double weight, bool needsTemperature)
    {
        if (needsTemperature) return "Temp-Controlled";
        foreach (var type in SIZE_ORDER)
        {
            if (Capacities().TryGetValue(type, out var c) && c.Capacity >= volume && c.MaxWeight >= weight) return type;
        }
        return SIZE_ORDER[^1]; 
    }

    
    public Recommendation ForItems(IEnumerable<Item> items)
    {
        var list = items.ToList();
        var volume = Math.Round((double)list.Sum(i => i.EstimatedVolumeM3 ?? 0), 2, MidpointRounding.AwayFromZero);
        var weight = Math.Round((double)list.Sum(i => i.EstimatedWeightKg ?? 0), 2, MidpointRounding.AwayFromZero);
        var needsTemperature = list.Any(i => i.Category?.RequiresTemperatureControl == true);
        var type = Recommend(volume, weight, needsTemperature);
        return new Recommendation
        {
            Type = type, Volume = volume, Weight = weight, NeedsTemperature = needsTemperature,
            LoadPercent = LoadPercent(type, volume),
            Capacity = Capacities().TryGetValue(type, out var c) ? c.Capacity : null,
        };
    }

    
    public int LoadPercent(string type, double volume)
    {
        var capacity = Capacities().TryGetValue(type, out var c) ? c.Capacity : 0;
        return capacity > 0 ? (int)Math.Round(volume / capacity * 100, MidpointRounding.AwayFromZero) : 0;
    }

    
    public string[] LargerTypes(string type)
    {
        if (type == "Temp-Controlled") return Array.Empty<string>();
        var i = Array.IndexOf(SIZE_ORDER, type);
        return SIZE_ORDER.Skip(i + 1).ToArray();
    }
}
