
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;
using TruckLink.Support.Exceptions;
using TruckLink.Support.Helpers;

namespace TruckLink.Support.Services;






public class BookingRejection
{
    public static readonly string[] REASONS =
    {
        "No suitable vehicle available on the requested date",
        "No crew available on the requested date",
        "Pickup or drop-off area not served",
        "Items not suitable for transport",
        "Duplicate request",
    };

    
    public const int MESSAGE_MAX = 500;

    private readonly BookingAcceptance _acceptance;
    private readonly Notifier _notifier;
    private readonly AppDbContext _db;

    public BookingRejection(BookingAcceptance acceptance, Notifier notifier, AppDbContext db)
    {
        _acceptance = acceptance; _notifier = notifier; _db = db;
    }

    
    
    
    
    public List<DateTime> AlternativeDates(Booking booking, int count = 2, int searchDays = 30)
    {
        var dates = new List<DateTime>();
        for (var day = 1; day <= searchDays && dates.Count < count; day++)
        {
            
            var probe = new Booking
            {
                BookingId = booking.BookingId, RecommendedVehicleType = booking.RecommendedVehicleType,
                PickupDatetime = booking.PickupDatetime.AddDays(day), CreatedAt = booking.CreatedAt,
            };
            if (probe.PickupDatetime > DateTime.Now && _acceptance.VehicleOptions(probe).Any(o => o.Reason == null))
                dates.Add(probe.PickupDatetime);
        }
        return dates;
    }

    
    public string DatesText(List<DateTime> dates, string joiner = "and")
    {
        if (dates.Count < 2) return dates.Count > 0 ? dates[0].ToString("dd MMMM", CultureInfo.InvariantCulture) : "";
        var (a, b) = (dates[0], dates[1]);
        var sameMonth = a.Month == b.Month && a.Year == b.Year;
        return (sameMonth ? a.ToString("dd", CultureInfo.InvariantCulture) : a.ToString("dd MMMM", CultureInfo.InvariantCulture))
               + " " + joiner + " " + b.ToString("dd MMMM", CultureInfo.InvariantCulture);
    }

    
    public string DefaultMessage(Booking booking, List<DateTime> dates)
    {
        var text = "All our " + booking.RecommendedVehicleType + "s are committed on " + booking.PickupDatetime.ToString("dd MMMM", CultureInfo.InvariantCulture) + ".";
        return dates.Count > 0
            ? text + " We can carry out your move on " + DatesText(dates, "or") + " at the same price - simply create a new booking with one of those dates and we will prioritise it."
            : text + " Please create a new booking for another date and we will prioritise it.";
    }

    public Announcement Reject(Booking booking, string reason, string message, bool offerDates, Models.Admin admin)
    {
        using var tx = _db.Database.BeginTransaction();   
        var locked = DbLock.Booking(_db, booking.BookingId);
        _db.Entry(locked).Reference(b => b.Customer).Load();
        if (locked.BookingStatus != "Pending")
            throw ValidationException.WithMessages("rejection_reason", locked.Reference + " was already " + locked.BookingStatus.ToLowerInvariant() + " by another admin.");

        
        List<DateTime> dates;
        if (offerDates && (dates = AlternativeDates(locked)).Count > 0)
        {
            var offer = " We can offer " + DatesText(dates, "or") + " instead.";
            if (!message.Contains(DatesText(dates, "or")) && (message + offer).Length <= MESSAGE_MAX)
                message += offer;
        }

        locked.BookingStatus = "Rejected";
        locked.RejectionReason = reason;
        _db.SaveChanges();

        
        _db.StorageRequests.Where(s => s.BookingId == locked.BookingId).ExecuteUpdate(s => s.SetProperty(x => x.StorageStatus, "Released"));

        var sent = _notifier.Customer(locked.Customer, "Booking Rejected", "Booking request rejected", message, admin.AdminId);
        tx.Commit();
        return sent;
    }
}
