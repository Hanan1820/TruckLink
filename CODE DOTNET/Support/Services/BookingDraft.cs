
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;
using TruckLink.Support.Helpers;

namespace TruckLink.Support.Services;


public class DraftItem
{
    public string item_name { get; set; } = "";
    public int category_id { get; set; }
    public int quantity { get; set; }
    public decimal? estimated_length_cm { get; set; }
    public decimal? estimated_width_cm { get; set; }
    public decimal? estimated_height_cm { get; set; }
    public decimal? estimated_volume_m3 { get; set; }
    public decimal? estimated_weight_kg { get; set; }
    public decimal? ai_confidence_score { get; set; }
    public string? measured_at { get; set; }
    public List<string> photos { get; set; } = new();
}


public class DraftStorage { public string end_date { get; set; } = ""; }






public class BookingDraft
{
    private const string KEY = "booking_draft";

    
    public static readonly List<KeyValuePair<string, string>> STEPS = new()
    {
        new("service", "Service"), new("locations", "Locations"), new("items", "Items & Photos"),
        new("measurement", "Measurement"), new("extras", "Services"), new("review", "Review"),
    };

    private readonly MeasurementService _measurement;
    private readonly VehicleRecommender _recommender;
    private readonly PricingService _pricing;
    private readonly StorageCalculator _storageCalculator;
    private readonly SessionStore _session;
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public BookingDraft(MeasurementService measurement, VehicleRecommender recommender, PricingService pricing,
        StorageCalculator storageCalculator, SessionStore session, AppDbContext db, IWebHostEnvironment env)
    {
        _measurement = measurement; _recommender = recommender; _pricing = pricing;
        _storageCalculator = storageCalculator; _session = session; _db = db; _env = env;
    }

    public T? Get<T>(string key, T? @default = default) => _session.Get(KEY + "." + key, @default);

    public void Put(Dictionary<string, object?> values)
    {
        foreach (var (k, v) in values) _session.Put(KEY + "." + k, v);   
    }

    
    public void Discard()
    {
        var key = Get<string>("key");
        if (!string.IsNullOrEmpty(key))
        {
            var dir = Path.Combine(_env.WebRootPath, "storage", "item_photos", "drafts", key);   
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
        _session.Forget(KEY);
    }

    

    public bool Completed(string step) => step switch
    {
        "service" => Service() != null,
        "locations" => Get<bool>("locations_done"),
        "items" => Items().Count != 0,
        "measurement" => Get<bool>("measurement_done"),
        "extras" => Get<bool>("extras_done"),
        _ => false,
    };

    
    public string FirstIncomplete()
    {
        foreach (var (step, _) in STEPS) if (!Completed(step)) return step;
        return "review";
    }

    public bool CanOpen(string step)
    {
        var order = STEPS.Select(s => s.Key).ToList();
        return order.IndexOf(step) <= order.IndexOf(FirstIncomplete());
    }

    
    public static int Number(string step) => STEPS.FindIndex(s => s.Key == step) + 1;

    

    public Service? Service()
    {
        var id = Get<int?>("service_id");
        return id != null ? Models.Service.ScopeOfType(Models.Service.ScopeActive(_db.Services), "Transport").FirstOrDefault(s => s.ServiceId == id) : null;
    }

    

    public DateTime? PickupAt()
    {
        var d = Get<string>("pickup_date"); var t = Get<string>("pickup_time");
        return !string.IsNullOrEmpty(d) && !string.IsNullOrEmpty(t) ? DateTime.Parse(d + " " + t, CultureInfo.InvariantCulture) : null;
    }

    
    public double? DistanceKm()
    {
        var c = new[] { "pickup_lat", "pickup_lng", "dropoff_lat", "dropoff_lng" }.Select(k => Get<double?>(k)).ToArray();
        if (c.Any(v => v == null)) return null;
        double Rad(double? v) => v!.Value * Math.PI / 180;
        var (lat1, lng1, lat2, lng2) = (Rad(c[0]), Rad(c[1]), Rad(c[2]), Rad(c[3]));
        var a = Math.Pow(Math.Sin((lat2 - lat1) / 2), 2) + Math.Cos(lat1) * Math.Cos(lat2) * Math.Pow(Math.Sin((lng2 - lng1) / 2), 2);
        return Math.Round(6371 * 2 * Math.Asin(Math.Min(1, Math.Sqrt(a))), 1, MidpointRounding.AwayFromZero);
    }

    
    public DateTime? ExpectedDelivery()
    {
        var release = Storage()?.end_date;
        if (!string.IsNullOrEmpty(release)) return DateTime.Parse(release, CultureInfo.InvariantCulture).Date.AddHours(14);
        return PickupAt()?.AddHours(5);
    }

    

    
    public Dictionary<string, DraftItem> Items() => Get<Dictionary<string, DraftItem>>("items") ?? new();

    
    public string AddItem(string name, int categoryId, int quantity, List<IFormFile> photos)
    {
        var key = Get<string>("key");
        if (key == null) { key = RandomString(20); Put(new() { ["key"] = key }); }   
        var uid = RandomString(10);

        var dir = Path.Combine(_env.WebRootPath, "storage", "item_photos", "drafts", key, uid);
        Directory.CreateDirectory(dir);
        var paths = new List<string>();
        var hashes = new List<string>();
        foreach (var f in photos)   
        {
            var file = RandomString(40) + Path.GetExtension(f.FileName).ToLowerInvariant();
            using (var fs = File.Create(Path.Combine(dir, file))) f.CopyTo(fs);
            paths.Add($"item_photos/drafts/{key}/{uid}/{file}");
            using var rs = f.OpenReadStream();
            hashes.Add(Convert.ToHexString(SHA1.HashData(ReadAll(rs))).ToLowerInvariant());   
        }

        var item = _measurement.Measure(new Item { ItemName = name, CategoryId = categoryId, Quantity = quantity }, hashes);

        SaveItem(uid, new DraftItem
        {
            item_name = item.ItemName, category_id = item.CategoryId, quantity = item.Quantity,
            estimated_length_cm = item.EstimatedLengthCm, estimated_width_cm = item.EstimatedWidthCm,
            estimated_height_cm = item.EstimatedHeightCm, estimated_volume_m3 = item.EstimatedVolumeM3,
            estimated_weight_kg = item.EstimatedWeightKg, ai_confidence_score = item.AiConfidenceScore,
            measured_at = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), photos = paths,
        });
        return uid;
    }

    
    public void CorrectItem(string uid, double length, double width, double height, double weight)
    {
        var item = ItemModels().First(i => i.DraftUid == uid).Item;
        item = _measurement.Correct(item, length, width, height, weight);
        var data = Items()[uid];
        data.estimated_length_cm = item.EstimatedLengthCm; data.estimated_width_cm = item.EstimatedWidthCm;
        data.estimated_height_cm = item.EstimatedHeightCm; data.estimated_volume_m3 = item.EstimatedVolumeM3;
        data.estimated_weight_kg = item.EstimatedWeightKg;
        SaveItem(uid, data);
    }

    public void RemoveItem(string uid)
    {
        var dir = Path.Combine(_env.WebRootPath, "storage", "item_photos", "drafts", Get<string>("key") ?? "", uid);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var items = Items();
        items.Remove(uid);
        Put(new() { ["items"] = items, ["measurement_done"] = false });
    }

    private void SaveItem(string uid, DraftItem item)
    {
        var items = Items();
        items[uid] = item;
        
        Put(new() { ["items"] = items, ["measurement_done"] = false });
    }

    
    
    
    
    public List<(string DraftUid, Item Item)> ItemModels()
    {
        var categories = _db.ItemCategories.ToDictionary(c => c.CategoryId);
        return Items().Select(kv =>
        {
            var d = kv.Value;
            var item = new Item
            {
                ItemName = d.item_name, CategoryId = d.category_id, Quantity = d.quantity,
                EstimatedLengthCm = d.estimated_length_cm, EstimatedWidthCm = d.estimated_width_cm, EstimatedHeightCm = d.estimated_height_cm,
                EstimatedVolumeM3 = d.estimated_volume_m3, EstimatedWeightKg = d.estimated_weight_kg, AiConfidenceScore = d.ai_confidence_score,
                MeasuredAt = d.measured_at != null ? DateTime.Parse(d.measured_at, CultureInfo.InvariantCulture) : null,
                Category = categories.GetValueOrDefault(d.category_id)!,
                Photos = d.photos.Select(p => new ItemPhoto { PhotoUrl = "storage/" + p }).ToList(),
            };
            return (kv.Key, item);
        }).ToList();
    }

    

    
    public Recommendation Recommendation() => _recommender.ForItems(ItemModels().Select(i => i.Item));

    
    public string? VehicleType()
    {
        if (Items().Count == 0) return null;
        var recommended = Recommendation().Type;
        var chosen = Get<string>("vehicle_type");
        return chosen != null && _recommender.LargerTypes(recommended).Contains(chosen) ? chosen : recommended;
    }

    
    public DraftStorage? Storage() => Get<DraftStorage>("storage");

    public StorageQuote? StorageQuote()
    {
        var storage = Storage(); var start = PickupAt();
        return storage != null && start != null ? _storageCalculator.Quote(start.Value, DateTime.Parse(storage.end_date, CultureInfo.InvariantCulture)) : null;
    }

    
    public List<PriceLine> Lines()
    {
        var service = Service(); var type = VehicleType();
        if (service == null || type == null) return new();
        (DateTime, DateTime?)? storage = Storage() != null && PickupAt() != null
            ? (PickupAt()!.Value, DateTime.Parse(Storage()!.end_date, CultureInfo.InvariantCulture))
            : null;
        return _pricing.Lines(service, type, Get<Dictionary<int, int>>("extras") ?? new(), storage);
    }

    public decimal? TransportFee()
    {
        var service = Service(); var type = VehicleType();
        return service != null && type != null ? _pricing.TransportFee(service, type) : null;
    }

    
    public decimal Total()
    {
        var lines = Lines();
        return lines.Count > 0 ? _pricing.Total(lines) : Service()?.BasePrice ?? 0m;
    }

    private static string RandomString(int length)
    {
        const string chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        return string.Create(length, 0, (span, _) => { for (var i = 0; i < span.Length; i++) span[i] = chars[RandomNumberGenerator.GetInt32(chars.Length)]; });
    }

    private static byte[] ReadAll(Stream s) { using var ms = new MemoryStream(); s.CopyTo(ms); return ms.ToArray(); }
}
