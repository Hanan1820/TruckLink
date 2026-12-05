
using System.Dynamic;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;
using TruckLink.Support.Helpers;

namespace TruckLink.Support.Services;







public class ReportBuilder
{
    public static readonly Dictionary<string, string[]> TYPES = new()
    {
        ["warehouse"] = new[] { "Warehouse occupancy", "bi-buildings", "Capacity, intake and release per warehouse" },
        ["revenue"] = new[] { "Revenue per service", "bi-cash-stack", "What each service earned" },
        ["satisfaction"] = new[] { "Customer satisfaction", "bi-star", "Ratings and comments on completed bookings" },
    };

    
    private static readonly string[] EARNING = { "Accepted", "Picked Up", "In Transit", "In Storage", "Out for Delivery", "Completed" };

    private readonly AppDbContext _db;
    public ReportBuilder(AppDbContext db) => _db = db;

    public dynamic Build(string type, DateTime from, DateTime to)
    {
        from = from.Date; to = to.Date.AddDays(1).AddTicks(-1);   
        return type switch
        {
            "warehouse" => Warehouse(from, to),
            "revenue" => Revenue(from, to),
            "satisfaction" => Satisfaction(from, to),
            _ => throw new ArgumentException("Unknown report " + type),
        };
    }

    private static dynamic Obj(params (string Key, object? Value)[] props)
    {
        IDictionary<string, object?> o = new ExpandoObject();
        foreach (var (k, v) in props) o[k] = v;
        return o;
    }

    private dynamic Warehouse(DateTime from, DateTime to)
    {
        var requests = _db.StorageRequests.ToList().GroupBy(s => s.WarehouseId).ToDictionary(g => g.Key, g => g.ToList());
        bool InPeriod(DateTime? d) => d != null && d >= from && d <= to;

        var rows = _db.Warehouses.Include(w => w.Keeper).OrderBy(w => w.WarehouseId).ToList().Select(w =>
        {
            var mine = requests.GetValueOrDefault(w.WarehouseId, new List<StorageRequest>());
            return Obj(
                ("Warehouse", w),
                ("Active", mine.Count(s => s.StorageStatus != "Released")),
                ("Intake", mine.Count(s => InPeriod(s.StartDate))),
                ("Released", mine.Count(s => s.StorageStatus == "Released" && InPeriod(s.EndDate))),
                ("Extended", mine.Count(s => s.ExtensionType != null && InPeriod(s.StartDate))),
                ("Fees", mine.Where(s => InPeriod(s.StartDate)).Sum(s => s.StorageFee)));
        }).ToList();

        var capacity = rows.Sum(r => (decimal)r.Warehouse.TotalCapacityM3);
        var used = rows.Sum(r => (decimal)r.Warehouse.UsedCapacityM3);
        return Obj(
            ("Kpis", new List<object[]>
            {
                new object[] { "bi-buildings", "--p", Helpers.Helpers.Num(capacity) + " m³", "Total capacity" },
                new object[] { "bi-box-seam", "--in", (capacity > 0 ? Math.Round(used / capacity * 100, MidpointRounding.AwayFromZero) : 0) + "%", "Occupied now" },
                new object[] { "bi-box-arrow-in-down", "--ok", rows.Sum(r => (int)r.Intake), "Intakes in the period" },
                new object[] { "bi-cash-stack", "--wn", Helpers.Helpers.Sar(rows.Sum(r => (decimal)r.Fees)) + " SAR", "Storage fees" },
            }),
            ("Rows", rows),
            ("ByStatus", _db.StorageRequests.GroupBy(s => s.StorageStatus).Select(g => new { g.Key, N = g.Count() }).ToDictionary(x => x.Key, x => x.N)));
    }

    private dynamic Revenue(DateTime from, DateTime to)
    {
        var lines = EarningLines(from, to).GroupBy(l => l.ServiceId).ToDictionary(g => g.Key, g => g.ToList());
        var rows = _db.Services.ToList()
            .OrderBy(s => s.ServiceType == "Transport" ? 1 : s.ServiceType == "Storage" ? 2 : 3).ThenBy(s => s.ServiceId)
            .Select(s =>
            {
                var l = lines.GetValueOrDefault(s.ServiceId, new List<BookingService>());
                return (Service: s, Lines: l.Count, Quantity: l.Sum(x => x.Quantity), Revenue: l.Sum(x => x.Subtotal));
            }).ToList();
        var byType = rows.GroupBy(r => r.Service.ServiceType).ToDictionary(g => g.Key, g => g.Sum(r => r.Revenue));
        var total = rows.Sum(r => r.Revenue);

        return Obj(
            ("Kpis", new List<object[]>
            {
                new object[] { "bi-cash-stack", "--p", Helpers.Helpers.Sar(total) + " SAR", "Booked revenue" },
                new object[] { "bi-truck", "--in", Helpers.Helpers.Sar(byType.GetValueOrDefault("Transport")) + " SAR", "Transport" },
                new object[] { "bi-buildings", "--ok", Helpers.Helpers.Sar(byType.GetValueOrDefault("Storage")) + " SAR", "Storage" },
                new object[] { "bi-stars", "--wn", Helpers.Helpers.Sar(byType.GetValueOrDefault("Value-Added")) + " SAR", "Value-added" },
            }),
            ("Rows", rows.Select(r => Obj(("Service", r.Service), ("Lines", r.Lines), ("Quantity", r.Quantity), ("Revenue", r.Revenue),
                ("Share", total > 0 ? r.Revenue / total * 100 : 0m))).ToList()),
            ("Payments", _db.Payments.Where(p => p.TransactionDate >= from && p.TransactionDate <= to)
                .GroupBy(p => p.PaymentStatus).Select(g => new { Status = g.Key, N = g.Count(), Amount = g.Sum(p => p.Amount) })
                .ToDictionary(x => x.Status, x => Obj(("N", x.N), ("Amount", x.Amount)))));
    }

    private dynamic Satisfaction(DateTime from, DateTime to)
    {
        var reviews = _db.Reviews.Include(r => r.Booking).ThenInclude(b => b.Driver).Include(r => r.Customer)
            .Where(r => r.CreatedAt >= from && r.CreatedAt <= to).OrderByDescending(r => r.CreatedAt).ToList();
        var count = reviews.Count;
        var drivers = reviews.Where(r => r.Booking.Driver != null).GroupBy(r => r.Booking.StaffId)
            .Select(g => Obj(("Driver", g.First().Booking.Driver), ("Reviews", g.Count()), ("Average", g.Average(r => r.Rating))))
            .OrderByDescending(d => (double)d.Average).ToList();

        return Obj(
            ("Kpis", new List<object[]>
            {
                new object[] { "bi-star", "--p", count, "Reviews" },
                new object[] { "bi-star-half", "--wn", count > 0 ? reviews.Average(r => r.Rating).ToString("0.0", CultureInfo.InvariantCulture) + " / 5" : "-", "Average rating" },
                new object[] { "bi-emoji-smile", "--ok", (count > 0 ? Math.Round(reviews.Count(r => r.Rating == 5) / (double)count * 100, MidpointRounding.AwayFromZero) : 0) + "%", "Five-star reviews" },
                new object[] { "bi-emoji-frown", "--dg", reviews.Count(r => r.Rating <= 2), "Low ratings (1–2)" },
            }),
            ("Rows", reviews),
            ("Distribution", new[] { 5, 4, 3, 2, 1 }.ToDictionary(r => r, r => reviews.Count(x => x.Rating == r))),
            ("Drivers", drivers));
    }

    private List<BookingService> EarningLines(DateTime from, DateTime to) =>
        _db.BookingServices.Where(l => EARNING.Contains(l.Booking.BookingStatus) && l.Booking.PickupDatetime >= from && l.Booking.PickupDatetime <= to).ToList();
}
