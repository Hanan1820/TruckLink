
using System.Globalization;
using TruckLink.Data;
using TruckLink.Models;

namespace TruckLink.Support.Services;






public class BookingSubmission
{
    private readonly BookingDraft _draft;
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public BookingSubmission(BookingDraft draft, AppDbContext db, IWebHostEnvironment env)
    {
        _draft = draft; _db = db; _env = env;
    }

    public Booking Submit(Models.Customer customer)
    {
        var lines = _draft.Lines();
        var items = _draft.Items();
        var moved = new List<string>();
        Booking booking;
        try
        {
            booking = Write(customer, lines, items, moved);
        }
        catch
        {
            foreach (var m in moved)   
            {
                var f = Path.Combine(_env.WebRootPath, "storage", m);
                if (File.Exists(f)) File.Delete(f);
            }
            throw;
        }
        
        _draft.Discard();
        return booking;
    }

    private Booking Write(Models.Customer customer, List<PriceLine> lines, Dictionary<string, DraftItem> items, List<string> moved)
    {
        using var tx = _db.Database.BeginTransaction();   
        var recommendation = _draft.Recommendation();
        var booking = new Booking
        {
            PickupAddress = _draft.Get<string>("pickup_address")!,
            PickupCity = _draft.Get<string>("pickup_city")!,
            DropoffAddress = _draft.Get<string>("dropoff_address")!,
            DropoffCity = _draft.Get<string>("dropoff_city")!,
            PickupDatetime = _draft.PickupAt()!.Value,
            TotalVolumeM3 = (decimal)recommendation.Volume,
            RecommendedVehicleType = _draft.VehicleType(),
            TransportFee = _draft.TransportFee(),
            TotalAmount = _draft.Total(),
            ExpectedDeliveryDatetime = _draft.ExpectedDelivery(),
            CustomerNotes = _draft.Get<string>("customer_notes"),
            DistanceKm = (decimal?)_draft.DistanceKm(),   
        };
        booking.CustomerId = customer.CustomerId;
        booking.BookingStatus = "Pending";
        booking.CreatedAt = DateTime.Now;
        _db.Bookings.Add(booking);
        _db.SaveChanges();

        foreach (var data in items.Values)
        {
            var item = new Item
            {
                BookingId = booking.BookingId, ItemName = data.item_name, CategoryId = data.category_id, Quantity = data.quantity,
                EstimatedLengthCm = data.estimated_length_cm, EstimatedWidthCm = data.estimated_width_cm, EstimatedHeightCm = data.estimated_height_cm,
                EstimatedVolumeM3 = data.estimated_volume_m3, EstimatedWeightKg = data.estimated_weight_kg, AiConfidenceScore = data.ai_confidence_score,
                MeasuredAt = data.measured_at != null ? DateTime.Parse(data.measured_at, CultureInfo.InvariantCulture) : null,
            };
            _db.Items.Add(item);   
            _db.SaveChanges();
            foreach (var path in data.photos)
            {
                var target = "item_photos/" + booking.BookingId + "/" + Path.GetFileName(path);
                var targetFile = Path.Combine(_env.WebRootPath, "storage", target);
                Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
                File.Copy(Path.Combine(_env.WebRootPath, "storage", path), targetFile, true);   
                moved.Add(target);
                _db.ItemPhotos.Add(new ItemPhoto { ItemId = item.ItemId, PhotoUrl = "storage/" + target, UploadedAt = DateTime.Now });
            }
            _db.SaveChanges();
        }

        foreach (var line in lines)
        {
            _db.BookingServices.Add(new BookingService   
            {
                BookingId = booking.BookingId, ServiceId = line.Service.ServiceId, Quantity = line.Quantity, Subtotal = line.Subtotal,
            });
        }
        _db.SaveChanges();
        tx.Commit();
        return booking;
    }
}
