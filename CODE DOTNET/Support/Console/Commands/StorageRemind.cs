
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;
using TruckLink.Support.Helpers;
using TruckLink.Support.Services;

namespace TruckLink.Support.Console.Commands;







public class StorageRemind
{
    public const string Signature = "storage:remind";
    public const string Description = "Remind customers that their free storage period ends soon";

    private readonly Notifier _notifier;
    private readonly AppDbContext _db;

    public StorageRemind(Notifier notifier, AppDbContext db) { _notifier = notifier; _db = db; }

    
    public int Handle(int days = 2)
    {
        var day = DateTime.Today.AddDays(days);
        var storages = _db.StorageRequests.Include(s => s.Booking).ThenInclude(b => b.Customer).Include(s => s.Warehouse)
            .Where(s => new[] { "Reserved", "Free Period", "Extended" }.Contains(s.StorageStatus) && s.FreePeriodEndDate.Date == day).ToList();

        var sent = 0;
        foreach (var storage in storages)
        {
            var booking = storage.Booking;
            if (new[] { "Cancelled", "Rejected", "Completed" }.Contains(booking.BookingStatus)) continue;

            var already = _db.Announcements.Any(a => a.CustomerId == booking.CustomerId && a.AnnouncementType == "Storage Reminder"
                                                     && EF.Functions.Like(a.Content, booking.Reference + "%") && a.SentAt.Date == DateTime.Today);
            if (already) continue;

            string after;
            if (storage.ExtensionType != null)
            {
                var unit = new Dictionary<string, string> { ["Daily"] = "day", ["Weekly"] = "week", ["Monthly"] = "month" }[storage.ExtensionType];
                after = " Your planned release is " + storage.EndDate?.ToString("dd MMM", CultureInfo.InvariantCulture) + ": " + storage.ExtensionUnits + " extra "
                        + (storage.ExtensionUnits == 1 ? unit : unit + "s")   
                        + " for " + Helpers.Helpers.Sar(storage.StorageFee) + " SAR.";
            }
            else
            {
                after = " Your items are released within the free week, so nothing extra is charged.";
            }

            _notifier.Customer(booking.Customer, "Storage Reminder", "Free storage ends soon",
                booking.Reference + ": your free storage period at " + storage.Warehouse.WarehouseName + " ends on "
                + storage.FreePeriodEndDate.ToString("dd MMM", CultureInfo.InvariantCulture) + "." + after + " You can change the release date in TruckLink → Storage.");
            sent++;
        }
        return sent;
    }
}
