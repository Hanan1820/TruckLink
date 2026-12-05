
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;
using TruckLink.Support.Helpers;
using TruckLink.ViewModels.Customer;

namespace TruckLink.Support.Services;








public class BookingUpdate
{
    private readonly PricingService _pricing;
    private readonly Notifier _notifier;
    private readonly AppDbContext _db;

    public BookingUpdate(PricingService pricing, Notifier notifier, AppDbContext db)
    {
        _pricing = pricing; _notifier = notifier; _db = db;
    }

    
    public (bool Requeued, bool Changed) Update(Booking booking, UpdateBookingRequest data, Dictionary<int, int>? extras)
    {
        using var tx = _db.Database.BeginTransaction();   
        booking = DbLock.Booking(_db, booking.BookingId);
        _db.Entry(booking).Reference(b => b.Customer).Load();
        _db.Entry(booking).Reference(b => b.StorageRequest).Load();

        var pickup = DateTime.Parse(data.PickupDate + " " + data.PickupTime, CultureInfo.InvariantCulture);
        var moved = pickup != booking.PickupDatetime;
        var rerouted = booking.PickupAddress != data.PickupAddress || booking.PickupCity != data.PickupCity
                       || booking.DropoffAddress != data.DropoffAddress || booking.DropoffCity != data.DropoffCity;
        var days = (int)(pickup.Date - booking.PickupDatetime.Date).TotalDays;

        
        booking.PickupAddress = data.PickupAddress.Trim(); booking.PickupCity = data.PickupCity;
        booking.DropoffAddress = data.DropoffAddress.Trim(); booking.DropoffCity = data.DropoffCity;
        booking.CustomerNotes = !string.IsNullOrWhiteSpace(data.CustomerNotes) ? data.CustomerNotes.Trim() : null;
        booking.PickupDatetime = pickup;

        var storage = booking.StorageRequest;
        if (storage != null && days != 0)
        {
            storage.StartDate = storage.StartDate.AddDays(days);
            storage.FreePeriodEndDate = storage.FreePeriodEndDate.AddDays(days);
            storage.EndDate = storage.EndDate?.AddDays(days);
        }

        booking.ExpectedDeliveryDatetime = storage?.EndDate != null
            ? storage.EndDate.Value.Date.AddHours(14)
            : pickup.AddHours(5);

        if (extras != null && booking.IsPending()) SetExtras(booking, extras);

        var requeued = booking.BookingStatus == "Accepted" && (moved || rerouted);
        if (requeued)
        {
            booking.BookingStatus = "Pending";
            booking.VehicleId = null;
            booking.StaffId = null;
        }

        var changed = _db.ChangeTracker.HasChanges();   
        _db.SaveChanges();

        if (requeued)
        {
            _notifier.Customer(booking.Customer, "Status Update", booking.Reference + " is waiting for approval again",
                booking.Reference + ": you changed the route or pickup time, so TruckLink reviews the booking again and assigns a vehicle for the new slot.");
        }
        tx.Commit();
        return (requeued, changed);
    }

    
    private void SetExtras(Booking booking, Dictionary<int, int> extras)
    {
        var services = Service.ScopeOfType(Service.ScopeActive(_db.Services), "Value-Added").ToDictionary(s => s.ServiceId);
        foreach (var (id, service) in services)
        {
            var qty = extras.GetValueOrDefault(id, 0);
            var line = _db.BookingServices.FirstOrDefault(l => l.BookingId == booking.BookingId && l.ServiceId == id);
            if (qty <= 0)
            {
                if (line != null) _db.BookingServices.Remove(line);
            }
            else if (line != null)   
            {
                line.Quantity = qty; line.Subtotal = _pricing.ValueAddedSubtotal(service, qty);
            }
            else
            {
                _db.BookingServices.Add(new BookingService { BookingId = booking.BookingId, ServiceId = id, Quantity = qty, Subtotal = _pricing.ValueAddedSubtotal(service, qty) });
            }
        }
        _db.SaveChanges();
        booking.TotalAmount = _db.BookingServices.Where(l => l.BookingId == booking.BookingId).Sum(l => l.Subtotal);
    }
}
