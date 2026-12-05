
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;
using TruckLink.Support.Exceptions;

namespace TruckLink.Support.Services;







public class JobWorkflow
{
    
    private static readonly Dictionary<string, string[]> NOTICES = new()
    {
        ["Picked Up"] = new[] { "Your items are picked up", "the crew has loaded your items." },
        ["In Transit"] = new[] { "Your move is in transit", "your items are on the way to :city." },
        ["In Storage"] = new[] { "Your items are in storage", "your items are safely in our warehouse until your release date." },
        ["Out for Delivery"] = new[] { "Out for delivery", "your items are on the way to :city." },
        ["Completed"] = new[] { "Delivered", "your move is complete. Thank you for choosing TruckLink - you can rate it in My Bookings." },
    };

    private readonly Notifier _notifier;
    private readonly BookingQueue _queue;
    private readonly AppDbContext _db;

    public JobWorkflow(Notifier notifier, BookingQueue queue, AppDbContext db)
    {
        _notifier = notifier; _queue = queue; _db = db;
    }

    public IQueryable<Booking> JobsQuery(Staff staff)
    {
        switch (staff.JobTitle)
        {
            case "Driver":
                return _db.Bookings.Where(b => b.StaffId == staff.StaffId);
            case "Warehouse Keeper":
                
                return _db.Bookings.Where(b => b.StorageRequest != null && b.StorageRequest.Warehouse.KeeperId == staff.StaffId);
            default:
                var ids = NoticedBookingIds(staff);
                return _db.Bookings.Where(b => ids.Contains(b.BookingId));
        }
    }

    public bool CanSee(Staff staff, Booking booking) => JobsQuery(staff).Any(b => b.BookingId == booking.BookingId);

    public bool Drives(Staff staff, Booking booking) => staff.JobTitle == "Driver" && booking.StaffId == staff.StaffId;

    
    public bool IsAcknowledged(Staff staff, Booking booking) => !AssignedNotices(staff, booking).Any(a => !a.IsRead);

    public void Acknowledge(Staff staff, Booking booking) =>
        AssignedNotices(staff, booking).ExecuteUpdate(s => s.SetProperty(a => a.IsRead, true));

    
    public void Decline(Staff staff, Booking booking, string reason)
    {
        if (booking.BookingStatus != "Accepted")
            throw ValidationException.WithMessages("reason", "Only a job that has not started can be declined.");

        using var tx = _db.Database.BeginTransaction();
        Acknowledge(staff, booking);
        _db.Entry(booking).Reference(b => b.Customer).Load();
        _queue.ReturnBooking(booking, "driver");
        _db.Announcements.Add(new Announcement
        {
            AdminId = null, CustomerId = null, StaffId = null, AnnouncementType = "Status Update",
            Title = booking.Reference + " declined by " + staff.FullName, Content = "Reason: " + reason, SentAt = DateTime.Now, IsRead = false,
        });
        _db.SaveChanges();
        tx.Commit();
    }

    
    public string Advance(Staff staff, Booking booking)
    {
        _db.Entry(booking).Reference(b => b.StorageRequest).Load();
        var next = booking.NextJobStatus();
        if (!Drives(staff, booking) || next == null)
            throw ValidationException.WithMessages("status", "This job cannot be moved on from " + booking.BookingStatus + ".");

        var storage = booking.StorageRequest;
        if (next == "Out for Delivery" && booking.BookingStatus == "In Storage" && storage != null && storage.StorageStatus != "Released")
            throw ValidationException.WithMessages("status", "The warehouse keeper records the release first - then the items can go out for delivery.");
        if (booking.BookingStatus == "Accepted" && DateTime.Now < booking.PickupDatetime.AddHours(-1))
            throw ValidationException.WithMessages("status", "The pickup is planned for " + booking.PickupDatetime.ToString("dd MMM, HH:mm", CultureInfo.InvariantCulture) + "; mark it picked up when you are there.");

        using var tx = _db.Database.BeginTransaction();
        Acknowledge(staff, booking);
        booking.BookingStatus = next;
        if (next == "Completed")
            booking.ExpectedDeliveryDatetime = DateTime.Now > booking.PickupDatetime ? DateTime.Now : booking.PickupDatetime;   
        _db.SaveChanges();

        
        _db.Entry(booking).Reference(b => b.Vehicle).Load();
        if (booking.Vehicle != null)
        {
            booking.Vehicle.VehicleStatus = new[] { "Picked Up", "In Transit", "Out for Delivery" }.Contains(next) ? "On Job" : "Available";
            _db.SaveChanges();
        }

        _db.Entry(booking).Reference(b => b.Customer).Load();
        var notice = NOTICES[next];
        _notifier.Customer(booking.Customer, "Status Update", notice[0], booking.Reference + ": " + notice[1].Replace(":city", booking.DropoffCity));
        tx.Commit();
        return next;
    }

    private IQueryable<Announcement> AssignedNotices(Staff staff, Booking booking) =>
        _db.Announcements.Where(a => a.StaffId == staff.StaffId && a.AnnouncementType == "Job Assigned"
                                     && EF.Functions.Like(a.Content, booking.Reference + "%"));

    
    private List<int> NoticedBookingIds(Staff staff) =>
        _db.Announcements.Where(a => a.StaffId == staff.StaffId && a.AnnouncementType == "Job Assigned").Select(a => a.Content).ToList()
            .Select(c => Regex.Match(c, @"^BK-\d{4}-(\d{6})") is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0)
            .Where(id => id != 0).Distinct().ToList();
}
