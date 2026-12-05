
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;
using TruckLink.Support.Exceptions;
using TruckLink.Support.Helpers;

namespace TruckLink.Support.Services;


public class VehicleOption
{
    public Vehicle Vehicle { get; set; } = null!;
    public string? Reason { get; set; }
    public string Status { get; set; } = "";
}


public class StaffOption
{
    public Staff Staff { get; set; } = null!;
    public string? Reason { get; set; }
    public double? Rating { get; set; }
    public int Jobs { get; set; }
}








public class BookingAcceptance
{
    
    public const int SLOT_HOURS = 5;

    
    public static readonly string[] HOLDING = { "Accepted", "Picked Up", "In Transit", "Out for Delivery" };

    private readonly CrewPlanner _crew;
    private readonly Notifier _notifier;
    private readonly AppDbContext _db;

    public BookingAcceptance(CrewPlanner crew, Notifier notifier, AppDbContext db)
    {
        _crew = crew; _notifier = notifier; _db = db;
    }

    public (DateTime Start, DateTime End) Slot(Booking booking) =>
        (booking.PickupDatetime, booking.PickupDatetime.AddHours(SLOT_HOURS));

    
    public Booking? Conflict(Booking booking, string column, int id)
    {
        var (start, end) = Slot(booking);
        var from = start.AddHours(-SLOT_HOURS);
        var q = _db.Bookings.Where(b => b.BookingId != booking.BookingId && HOLDING.Contains(b.BookingStatus)
                                        && b.PickupDatetime < end && b.PickupDatetime > from);
        q = column == "vehicle_id" ? q.Where(b => b.VehicleId == id) : q.Where(b => b.StaffId == id);   
        return q.OrderBy(b => b.PickupDatetime).FirstOrDefault();
    }

    
    public List<VehicleOption> VehicleOptions(Booking booking)
    {
        return _db.Vehicles.Where(v => v.VehicleType == booking.RecommendedVehicleType).OrderBy(v => v.PlateNumber).ToList()
            .Select(vehicle =>
            {
                var conflict = vehicle.VehicleStatus == "Available" ? Conflict(booking, "vehicle_id", vehicle.VehicleId) : null;
                string? reason = vehicle.VehicleStatus switch
                {
                    "Maintenance" => "In maintenance",
                    "Out of Service" => "Out of service",
                    "On Job" => "On another job",
                    _ when conflict != null => "Assigned to " + conflict.Reference + " until " + conflict.PickupDatetime.AddHours(SLOT_HOURS).ToString("HH:mm"),
                    _ => null,
                };
                return new VehicleOption
                {
                    Vehicle = vehicle, Reason = reason,
                    Status = reason == null ? "Available" : (conflict != null || vehicle.VehicleStatus == "On Job" ? "On Job" : vehicle.VehicleStatus),
                };
            })
            .OrderBy(o => o.Reason == null ? 0 : 1).ToList();   
    }

    
    public List<StaffOption> DriverOptions(Booking booking)
    {
        return StaffOptions(booking, "Driver").Select(option =>
        {
            var staffId = option.Staff.StaffId;
            option.Rating = _db.Reviews.Where(r => r.Booking.StaffId == staffId).Average(r => (double?)r.Rating);   
            option.Jobs = _db.Bookings.Count(b => b.StaffId == staffId && b.BookingStatus == "Completed");
            return option;
        }).ToList();
    }

    
    public List<StaffOption> MoverOptions(Booking booking) => StaffOptions(booking, "Mover");

    
    public int RecommendedCrew(Booking booking) =>
        _crew.RecommendedSize((double)(booking.TotalVolumeM3 ?? 0), WithAssembly(booking));

    
    
    
    
    
    
    public List<int> DefaultCrew(Booking booking)
    {
        var free = MoverOptions(booking).Where(o => o.Reason == null).Select(o => o.Staff).ToList();
        var booked = _db.BookingServices.Include(l => l.Service).Where(l => l.BookingId == booking.BookingId)
            .Select(l => l.Service.ServiceName).ToList();
        var wanted = new List<string>();
        if (booked.Contains("Assembly & Disassembly")) wanted.Add("assembly");
        if (booked.Contains("Packing & Protection")) wanted.Add("packing");

        var crew = wanted.Select(s => free.FirstOrDefault(m => m.Specialty == s)?.StaffId).Where(id => id != null).Select(id => id!.Value).ToList();
        return crew.Concat(free.Select(m => m.StaffId).Except(crew)).Take(RecommendedCrew(booking)).ToList();
    }

    public bool WithAssembly(Booking booking) =>
        _db.BookingServices.Any(l => l.BookingId == booking.BookingId && l.Service.ServiceName == "Assembly & Disassembly");

    public bool HasStorage(Booking booking) =>
        _db.BookingServices.Any(l => l.BookingId == booking.BookingId && l.Service.ServiceType == "Storage");

    
    public Warehouse? WarehouseFor(Booking booking) =>
        _db.Warehouses.FirstOrDefault(w => w.City == booking.DropoffCity)
        ?? _db.Warehouses.FirstOrDefault(w => w.City == booking.PickupCity)
        ?? _db.Warehouses.OrderBy(w => w.WarehouseId).FirstOrDefault();

    
    
    
    
    
    public List<Announcement> Accept(Booking booking, Vehicle vehicle, Staff driver, List<Staff> movers, Models.Admin admin)
    {
        using var tx = _db.Database.BeginTransaction();   
        var locked = DbLock.Booking(_db, booking.BookingId);
        _db.Entry(locked).Reference(b => b.Customer).Load();
        if (locked.BookingStatus != "Pending")
            throw ValidationException.WithMessages("vehicle_id", locked.Reference + " was already " + locked.BookingStatus.ToLowerInvariant() + " by another admin.");

        var vehicleOption = VehicleOptions(locked).FirstOrDefault(o => o.Vehicle.VehicleId == vehicle.VehicleId);
        var reason = vehicleOption != null ? vehicleOption.Reason : "not a " + locked.RecommendedVehicleType;
        if (!string.IsNullOrEmpty(reason))
            throw ValidationException.WithMessages("vehicle_id", vehicle.PlateNumber + " cannot take this job: " + LcFirst(reason) + ".");

        var driverOption = DriverOptions(locked).FirstOrDefault(o => o.Staff.StaffId == driver.StaffId);
        reason = driverOption != null ? driverOption.Reason : "not a driver";
        if (!string.IsNullOrEmpty(reason))
            throw ValidationException.WithMessages("driver_id", driver.FullName + " cannot take this job: " + LcFirst(reason) + ".");

        locked.BookingStatus = "Accepted";
        locked.VehicleId = vehicle.VehicleId;
        locked.StaffId = driver.StaffId;
        _db.SaveChanges();

        var storage = HasStorage(locked) ? ReserveStorage(locked) : null;
        var when = locked.PickupDatetime.ToString("dd MMM", CultureInfo.InvariantCulture) + " at " + locked.PickupDatetime.ToString("HH:mm");
        var route = ShortAddress(locked.PickupAddress) + " → " + ShortAddress(locked.DropoffAddress);
        var crewText = movers.Count > 0 ? " and a " + movers.Count + "-person crew" : "";   

        var sent = new List<Announcement>
        {
            _notifier.Customer(locked.Customer, "Booking Accepted", "Your booking is confirmed",
                $"{locked.Reference} is accepted. {vehicle.VehicleType} {vehicle.PlateNumber}{crewText} are reserved for {when}."
                + (storage != null ? $" Your items are stored at {storage.Warehouse.WarehouseName}, free until {storage.FreePeriodEndDate.ToString("dd MMM", CultureInfo.InvariantCulture)}." : ""),
                admin.AdminId),
            _notifier.Staff(driver, "Job Assigned", "New job assigned",
                $"{locked.Reference} · {locked.PickupDatetime.ToString("dd MMM, HH:mm", CultureInfo.InvariantCulture)} · {route}. Vehicle {vehicle.PlateNumber}.", admin.AdminId),
        };
        foreach (var mover in movers)
        {
            sent.Add(_notifier.Staff(mover, "Job Assigned", "New job assigned",
                $"{locked.Reference} · {locked.PickupDatetime.ToString("dd MMM, HH:mm", CultureInfo.InvariantCulture)} · {route}. Moving crew with {driver.FullName}.", admin.AdminId));
        }
        tx.Commit();
        return sent;
    }

    
    
    
    
    private StorageRequest ReserveStorage(Booking booking)
    {
        var existing = _db.StorageRequests.Include(s => s.Warehouse).FirstOrDefault(s => s.BookingId == booking.BookingId);
        var warehouse = existing?.Warehouse ?? WarehouseFor(booking)!;
        var start = booking.PickupDatetime.Date;
        var release = booking.ExpectedDeliveryDatetime?.Date;
        var extension = _db.BookingServices.Include(l => l.Service).Where(l => l.BookingId == booking.BookingId).ToList()
            .FirstOrDefault(l => l.Service.ServiceType == "Storage" && l.Service.PricingUnit != "first 7 days");

        
        var storage = existing ?? new StorageRequest { BookingId = booking.BookingId };
        storage.WarehouseId = warehouse.WarehouseId;
        storage.StorageLocation = existing?.StorageLocation ?? FreeLocation(warehouse);
        storage.StartDate = start;
        storage.FreePeriodEndDate = start.AddDays(StorageCalculator.FREE_DAYS);
        storage.EndDate = release;
        storage.ExtensionType = extension != null
            ? new Dictionary<string, string> { ["per day"] = "Daily", ["per week"] = "Weekly", ["per month"] = "Monthly" }[extension.Service.PricingUnit]
            : null;
        storage.ExtensionUnits = extension?.Quantity;
        storage.StorageFee = extension?.Subtotal ?? 0m;
        storage.StorageStatus = "Reserved";
        if (existing == null) _db.StorageRequests.Add(storage);
        _db.SaveChanges();
        storage.Warehouse = warehouse;   
        return storage;
    }

    
    private string FreeLocation(Warehouse warehouse)
    {
        var words = Regex.Replace(warehouse.WarehouseName, @"^Warehouse\s+", "", RegexOptions.IgnoreCase).Trim().Split(' ');
        var prefix = string.Concat(words.Select(w => w.Length > 0 ? w[..1].ToUpperInvariant() : "").Take(2)).PadRight(2, 'X');
        var taken = _db.StorageRequests.Where(s => s.WarehouseId == warehouse.WarehouseId && s.StorageStatus != "Released")
            .Select(s => s.StorageLocation).ToList();
        foreach (var row in new[] { "A", "B", "C", "D", "E", "F" })
            for (var bay = 1; bay <= 99; bay++)
            {
                var location = $"{prefix}-{row}-{bay:D2}";
                if (!taken.Contains(location)) return location;
            }
        return prefix + "-Z-99";
    }

    
    private static string ShortAddress(string address) => string.Join(",", address.Split(',').Take(2));

    private List<StaffOption> StaffOptions(Booking booking, string title)
    {
        var at = booking.PickupDatetime;
        return Staff.ScopeTitled(_db.Staff, title).Where(s => s.StaffStatus != "Inactive").OrderBy(s => s.StaffId).ToList()
            .Select(staff =>
            {
                var conflict = title == "Driver" ? Conflict(booking, "staff_id", staff.StaffId) : null;
                string? reason =
                    staff.StaffStatus == "On Leave" ? "On leave"
                    : !staff.IsOnShiftAt(at) ? "Off shift at " + at.ToString("HH:mm") + " (works " + staff.ShiftStartLabel + "–" + staff.ShiftEndLabel + ")"
                    : conflict != null ? "On " + conflict.Reference + " at " + conflict.PickupDatetime.ToString("HH:mm")
                    : null;
                return new StaffOption { Staff = staff, Reason = reason };
            })
            .OrderBy(o => o.Reason == null ? 0 : 1).ToList();
    }

    private static string LcFirst(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];
}
