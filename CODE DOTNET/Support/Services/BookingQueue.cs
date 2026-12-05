
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;

namespace TruckLink.Support.Services;






public class BookingQueue
{
    private readonly Notifier _notifier;
    private readonly AppDbContext _db;

    public BookingQueue(Notifier notifier, AppDbContext db) { _notifier = notifier; _db = db; }

    
    public List<Booking> UpcomingFor(Vehicle vehicle) =>
        _db.Bookings.Include(b => b.Customer).Where(b => b.VehicleId == vehicle.VehicleId && b.BookingStatus == "Accepted")
            .OrderBy(b => b.PickupDatetime).ToList();

    public List<Booking> UpcomingFor(Staff staff) =>
        _db.Bookings.Include(b => b.Customer).Where(b => b.StaffId == staff.StaffId && b.BookingStatus == "Accepted")
            .OrderBy(b => b.PickupDatetime).ToList();

    
    public List<Booking> ReturnToQueue(Vehicle vehicle, int? adminId = null)
    {
        var bookings = UpcomingFor(vehicle);
        foreach (var booking in bookings) ReturnBooking(booking, "vehicle", adminId);
        return bookings;
    }

    public List<Booking> ReturnToQueue(Staff staff, int? adminId = null)
    {
        var bookings = UpcomingFor(staff);
        foreach (var booking in bookings) ReturnBooking(booking, "driver", adminId);
        return bookings;
    }

    
    public void ReturnBooking(Booking booking, string lost, int? adminId = null)
    {
        booking.BookingStatus = "Pending";
        booking.VehicleId = null;
        booking.StaffId = null;
        _db.SaveChanges();
        _notifier.Customer(booking.Customer, "Status Update", booking.Reference + " is being re-planned",
            booking.Reference + ": the " + lost + " assigned to your booking is no longer available. "
            + "We are assigning a new one - your pickup date and price do not change.", adminId);
    }
}
