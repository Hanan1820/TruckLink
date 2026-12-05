
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;
using TruckLink.Support.Exceptions;
using TruckLink.Support.Helpers;

namespace TruckLink.Support.Services;







public class StorageChange
{
    public static readonly string[] CHANGEABLE = { "Reserved", "Free Period", "Extended" };

    private readonly StorageCalculator _calculator;
    private readonly PaymentLedger _ledger;
    private readonly AppDbContext _db;

    public StorageChange(StorageCalculator calculator, PaymentLedger ledger, AppDbContext db)
    {
        _calculator = calculator; _ledger = ledger; _db = db;
    }

    public bool CanChange(StorageRequest storage)
    {
        _db.Entry(storage).Reference(s => s.Booking).Load();
        return CHANGEABLE.Contains(storage.StorageStatus)
               && !new[] { "Cancelled", "Rejected", "Completed", "Out for Delivery" }.Contains(storage.Booking.BookingStatus);
    }

    
    public DateTime Earliest(StorageRequest storage) => storage.StartDate > DateTime.Today ? storage.StartDate : DateTime.Today;

    
    public StorageQuote Quote(StorageRequest storage, DateTime end)
    {
        _db.Entry(storage).Reference(s => s.Booking).Load();
        var booking = storage.Booking;
        var lines = ExtensionLines(storage);
        var ids = lines.Select(l => l.BookingServiceId).ToList();
        var paid = _ledger.Lines(booking).Where(kv => ids.Contains(kv.Key)).Sum(kv => kv.Value.Paid);
        var quote = _calculator.Quote(storage.StartDate, end);
        if (paid > 0 && lines.Count > 0)
        {
            
            var service = lines[0].Service;
            var type = new Dictionary<string, string> { ["Daily"] = "per day", ["Weekly"] = "per week", ["Monthly"] = "per month" }
                .First(kv => kv.Value == service.PricingUnit).Key;
            var unitDays = StorageCalculator.UNIT_DAYS.First(kv => kv.Key == type).Value;
            var units = (int)Math.Ceiling(quote.BillableDays / (double)unitDays);
            quote.ExtensionType = units > 0 ? type : null;
            quote.ExtensionUnits = units > 0 ? units : null;
            quote.UnitPrice = service.BasePrice;
            quote.Fee = Math.Round(units * service.BasePrice, 2, MidpointRounding.AwayFromZero);
            quote.Service = units > 0 ? service : null;
        }
        quote.Paid = paid;   
        return quote;
    }

    public StorageQuote Change(StorageRequest storage, DateTime end)
    {
        var quote = Quote(storage, end);
        if (quote.Fee + 0.004m < quote.Paid)
            throw ValidationException.WithMessages("end_date", "You already paid " + Helpers.Helpers.Sar(quote.Paid) + " SAR for extra storage days, so the release can only move later. Call " + SupportPhone + " to bring it forward.");

        using var tx = _db.Database.BeginTransaction();
        var booking = storage.Booking;
        foreach (var line in ExtensionLines(storage))
            if (quote.Service == null || line.ServiceId != quote.Service.ServiceId) _db.BookingServices.Remove(line);
        _db.SaveChanges();

        if (quote.Service != null)
        {
            var existing = _db.BookingServices.FirstOrDefault(l => l.BookingId == booking.BookingId && l.ServiceId == quote.Service.ServiceId);   
            if (existing != null) { existing.Quantity = quote.ExtensionUnits!.Value; existing.Subtotal = quote.Fee; }
            else _db.BookingServices.Add(new BookingService { BookingId = booking.BookingId, ServiceId = quote.Service.ServiceId, Quantity = quote.ExtensionUnits!.Value, Subtotal = quote.Fee });
            _db.SaveChanges();
        }

        storage.EndDate = end.Date;
        storage.ExtensionType = quote.ExtensionType;
        storage.ExtensionUnits = quote.ExtensionUnits;
        storage.StorageFee = quote.Fee;
        if (storage.StorageStatus is "Free Period" or "Extended")
            storage.StorageStatus = quote.Fee > 0 ? "Extended" : "Free Period";
        _db.SaveChanges();

        booking.TotalAmount = _db.BookingServices.Where(l => l.BookingId == booking.BookingId).Sum(l => l.Subtotal);
        booking.ExpectedDeliveryDatetime = end.Date.AddHours(14);   
        _db.SaveChanges();
        tx.Commit();
        return quote;
    }

    
    public static string SupportPhone { get; set; } = "+966 11 000 0000";

    private List<BookingService> ExtensionLines(StorageRequest storage) =>
        _db.BookingServices.Include(l => l.Service)
            .Where(l => l.BookingId == storage.BookingId && l.Service.ServiceType == "Storage" && l.Service.PricingUnit != "first 7 days").ToList();
}
