
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;
using TruckLink.Support.Helpers;

namespace TruckLink.Support.Services;


public class LedgerRow
{
    public BookingService Line { get; set; } = null!;
    public decimal Subtotal { get; set; }
    public decimal Paid { get; set; }
    public decimal Due { get; set; }
    public List<Payment> Payments { get; set; } = new();
}






public class PaymentLedger
{
    
    public static readonly string[] PAYABLE = { "Accepted", "Picked Up", "In Transit", "In Storage", "Out for Delivery", "Completed" };

    public static readonly string[] METHODS = { "Mada", "Credit Card", "Apple Pay", "STC Pay" };

    private static readonly Dictionary<string, int> ORDER = new() { ["Transport"] = 1, ["Value-Added"] = 2, ["Storage"] = 3 };

    private readonly Notifier _notifier;
    private readonly AppDbContext _db;

    public PaymentLedger(Notifier notifier, AppDbContext db) { _notifier = notifier; _db = db; }

    
    public Dictionary<int, LedgerRow> Lines(Booking booking)
    {
        
        _db.Entry(booking).Collection(b => b.BookingServices).Query().Include(l => l.Service).Load();
        _db.Entry(booking).Collection(b => b.Payments).Load();

        var rows = new Dictionary<int, LedgerRow>();
        foreach (var l in booking.BookingServices.Where(l => l.Subtotal > 0)
                     .OrderBy(l => ORDER.GetValueOrDefault(l.Service.ServiceType, 9)).ThenBy(l => l.BookingServiceId))
            rows[l.BookingServiceId] = new LedgerRow { Line = l, Subtotal = l.Subtotal, Paid = 0m };

        var paid = booking.Payments.Where(p => p.PaymentStatus == "Paid").OrderBy(p => p.PaymentId);
        var rest = new List<Payment>();
        foreach (var payment in paid)   
        {
            var id = rows.FirstOrDefault(r => r.Value.Paid == 0 && Math.Abs(r.Value.Subtotal - payment.Amount) < 0.005m);
            if (id.Value == null) { rest.Add(payment); continue; }
            id.Value.Paid = payment.Amount;
            id.Value.Payments.Add(payment);
        }
        foreach (var payment in rest)   
        {
            var left = payment.Amount;
            foreach (var row in rows.Values)
            {
                var open = row.Subtotal - row.Paid;
                if (left <= 0.004m || open <= 0.004m) continue;
                var take = Math.Min(open, left);
                row.Paid += take;
                row.Payments.Add(payment);
                left -= take;
            }
        }
        foreach (var row in rows.Values) row.Due = Math.Round(Math.Max(0, row.Subtotal - row.Paid), 2, MidpointRounding.AwayFromZero);
        return rows;
    }

    public decimal Due(Booking booking) =>
        PAYABLE.Contains(booking.BookingStatus) ? Lines(booking).Values.Sum(r => r.Due) : 0m;

    public bool CanPay(Booking booking) => Due(booking) > 0;

    
    public string ServiceOf(Payment payment)
    {
        var names = Lines(payment.Booking).Values.Where(r => r.Payments.Any(p => p.PaymentId == payment.PaymentId))
            .Select(r => r.Line.Service.ServiceName).ToList();
        if (names.Count == 0)   
        {
            names = payment.Booking.BookingServices.Where(l => Math.Abs(l.Subtotal - payment.Amount) < 0.005m)
                .Take(1).Select(l => l.Service.ServiceName).ToList();
        }
        var joined = string.Join(" + ", names);
        return joined == "" ? "Booking services" : joined;
    }

    
    
    
    
    public List<Payment> Pay(Booking booking, List<int> lineIds, string method, bool declined = false)
    {
        using var tx = _db.Database.BeginTransaction();   
        DbLock.Booking(_db, booking.BookingId);
        _db.Entry(booking).Collection(b => b.Payments).IsLoaded = false;   
        var due = Lines(booking).Where(kv => lineIds.Contains(kv.Key) && kv.Value.Due > 0).Select(kv => kv.Value).ToList();
        var payments = new List<Payment>();
        foreach (var row in due)
        {
            var attempt = _db.Payments.Where(p => p.BookingId == booking.BookingId && p.PaymentStatus == "Payment Pending" && p.Amount == row.Due)
                .OrderBy(p => p.PaymentId).FirstOrDefault();
            var payment = attempt ?? new Payment { BookingId = booking.BookingId, InvoiceNumber = NextInvoiceNumber(), Amount = row.Due };
            payment.PaymentMethod = method;
            payment.PaymentStatus = declined ? "Failed" : "Paid";
            payment.TransactionDate = DateTime.Now;
            if (attempt == null) _db.Payments.Add(payment);
            _db.SaveChanges();
            if (!declined)
            {
                payment.RefNumber = $"PG-{booking.BookingId}-{payment.PaymentId:D4}";
                _db.SaveChanges();
            }
            payments.Add(payment);
        }
        if (!declined && payments.Count > 0)
        {
            _db.Entry(booking).Reference(b => b.Customer).Load();
            _notifier.Customer(booking.Customer, "Payment Confirmed", "Payment received",
                booking.Reference + ": we received " + Helpers.Helpers.Sar(payments.Sum(p => p.Amount)) + " SAR by " + method + ". Your invoices are in TruckLink → Invoices.");
        }
        tx.Commit();
        return payments;
    }

    
    private string NextInvoiceNumber()
    {
        var prefix = "INV-" + DateTime.Now.Year + "-";
        
        var last = _db.Payments.FromSqlRaw("SELECT * FROM payments WITH (UPDLOCK) WHERE invoice_number LIKE {0}", prefix + "%")
            .Max(p => p.InvoiceNumber);
        return prefix + (last != null ? int.Parse(last[prefix.Length..]) + 1 : 1).ToString("D5");
    }
}
