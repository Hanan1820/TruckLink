
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;
using TruckLink.Support.Exceptions;
using TruckLink.Support.Helpers;

namespace TruckLink.Support.Services;






public class WarehouseKeeping
{
    public const string LOCATION_REGEX = "^[A-Z]{2}-[A-Z]-[0-9]{2}$";

    private readonly Notifier _notifier;
    private readonly StorageChange _change;
    private readonly AppDbContext _db;

    public WarehouseKeeping(Notifier notifier, StorageChange change, AppDbContext db)
    {
        _notifier = notifier; _change = change; _db = db;
    }

    public bool CanIntake(StorageRequest s)
    {
        _db.Entry(s).Reference(x => x.Booking).Load();
        return s.StorageStatus == "Reserved" && new[] { "Picked Up", "In Transit", "In Storage" }.Contains(s.Booking.BookingStatus);
    }

    public bool CanRelease(StorageRequest s) => s.StorageStatus is "Free Period" or "Extended";

    
    public void Intake(StorageRequest storage, string location)
    {
        if (!CanIntake(storage))
            throw ValidationException.WithMessages("storage_location", "This booking is not on its way to the warehouse.");
        CheckBay(storage, location);

        using var tx = _db.Database.BeginTransaction();
        var warehouse = DbLock.Warehouse(_db, storage.WarehouseId);
        var volume = storage.Booking.TotalVolumeM3 ?? 0m;
        if (warehouse.UsedCapacityM3 + volume > warehouse.TotalCapacityM3)
            throw ValidationException.WithMessages("storage_location", warehouse.WarehouseName + " has no room for " + Helpers.Helpers.Num(volume) + " m³.");

        var days = (int)(DateTime.Today - storage.StartDate.Date).TotalDays;
        if (days != 0)
        {
            storage.StartDate = storage.StartDate.AddDays(days);
            storage.FreePeriodEndDate = storage.FreePeriodEndDate.AddDays(days);
            storage.EndDate = storage.EndDate?.AddDays(days);
        }
        storage.StorageLocation = location;
        storage.StorageStatus = storage.StorageFee > 0 ? "Extended" : "Free Period";
        _db.SaveChanges();

        warehouse.UsedCapacityM3 = Math.Round(warehouse.UsedCapacityM3 + volume, 2, MidpointRounding.AwayFromZero);
        _db.SaveChanges();

        _db.Entry(storage.Booking).Reference(b => b.Customer).Load();
        _notifier.Customer(storage.Booking.Customer, "Status Update", "Your items are in storage",
            storage.Booking.Reference + ": your items are stored at " + warehouse.WarehouseName + ", bay " + location + ". Free until " + storage.FreePeriodEndDate.ToString("dd MMM", CultureInfo.InvariantCulture) + ".");
        tx.Commit();
    }

    public void Move(StorageRequest storage, string location)
    {
        if (!CanRelease(storage))
            throw ValidationException.WithMessages("storage_location", "Only stored items can move to another bay.");
        CheckBay(storage, location);
        storage.StorageLocation = location;   
        _db.SaveChanges();
    }

    
    public void Release(StorageRequest storage)
    {
        if (!CanRelease(storage))
            throw ValidationException.WithMessages("release", "Only stored items can be released.");

        using var tx = _db.Database.BeginTransaction();
        var today = DateTime.Today;
        if (storage.EndDate == null || today < storage.EndDate)
        {
            var target = today > storage.StartDate ? today : storage.StartDate;   
            var quote = _change.Quote(storage, target);
            if (quote.Fee + 0.004m >= quote.Paid)
            {
                _change.Change(storage, target);
                _db.Entry(storage).Reload();   
            }
        }
        storage.StorageStatus = "Released";
        _db.SaveChanges();

        var warehouse = DbLock.Warehouse(_db, storage.WarehouseId);
        _db.Entry(storage).Reference(s => s.Booking).Load();
        warehouse.UsedCapacityM3 = Math.Max(0, Math.Round(warehouse.UsedCapacityM3 - (storage.Booking.TotalVolumeM3 ?? 0m), 2, MidpointRounding.AwayFromZero));
        _db.SaveChanges();

        _db.Entry(storage.Booking).Reference(b => b.Customer).Load();
        _notifier.Customer(storage.Booking.Customer, "Status Update", "Your items left the warehouse",
            storage.Booking.Reference + ": your items are released from " + warehouse.WarehouseName + " and are being prepared for delivery.");
        tx.Commit();
    }

    private void CheckBay(StorageRequest storage, string location)
    {
        if (!Regex.IsMatch(location, LOCATION_REGEX))
            throw ValidationException.WithMessages("storage_location", "Use the bay format two letters, a row letter and a number, e.g. RN-B-14.");
        var taken = _db.StorageRequests.Any(s => s.WarehouseId == storage.WarehouseId && s.StorageLocation == location
                                                 && (s.StorageStatus == "Free Period" || s.StorageStatus == "Extended") && s.StorageId != storage.StorageId);
        if (taken)
            throw ValidationException.WithMessages("storage_location", "Bay " + location + " is already in use.");
    }
}
