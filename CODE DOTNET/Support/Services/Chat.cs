
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;

namespace TruckLink.Support.Services;


public class ChatThread
{
    public Booking Booking { get; set; } = null!;
    public Message? Last { get; set; }
    public int Unread { get; set; }
}





public class Chat
{
    private readonly AppDbContext _db;
    public Chat(AppDbContext db) => _db = db;

    
    public bool IsOpen(Booking booking) =>
        booking.StaffId != null && booking.BookingStatus is not ("Cancelled" or "Rejected");

    
    public List<ChatThread> Threads(Support.Auth.Authenticatable me)
    {
        var isCustomer = me is Models.Customer;
        var other = isCustomer ? "Staff" : "Customer";
        var bookings = _db.Bookings.Include(b => b.Customer).Include(b => b.Driver)
            .Where(b => b.StaffId != null)
            .Where(b => isCustomer ? b.CustomerId == me.AuthIdentifier : b.StaffId == me.AuthIdentifier)   
            .ToList();
        var ids = bookings.Select(b => b.BookingId).ToList();
        var last = _db.Messages.Where(m => ids.Contains(m.BookingId)).OrderBy(m => m.SentAt).ThenBy(m => m.MessageId)
            .ToList().GroupBy(m => m.BookingId).ToDictionary(g => g.Key, g => g.ToList());

        return bookings.Select(b => new ChatThread
            {
                Booking = b,
                Last = last.TryGetValue(b.BookingId, out var l) ? l.Last() : null,
                Unread = last.TryGetValue(b.BookingId, out var l2) ? l2.Count(m => m.SenderType == other && !m.IsRead) : 0,
            })
            .OrderByDescending(t => t.Last?.SentAt ?? DateTime.MinValue).ThenByDescending(t => t.Booking.PickupDatetime)
            .ToList();
    }

    public List<Message> Messages(Booking booking) =>
        _db.Messages.Where(m => m.BookingId == booking.BookingId).OrderBy(m => m.SentAt).ThenBy(m => m.MessageId).ToList();

    
    public void MarkRead(Booking booking, string readerSide)
    {
        var from = readerSide == "Customer" ? "Staff" : "Customer";
        _db.Messages.Where(m => m.BookingId == booking.BookingId && m.SenderType == from && !m.IsRead)
            .ExecuteUpdate(s => s.SetProperty(m => m.IsRead, true));
    }

    public Message Send(Booking booking, string side, string text)
    {
        var message = new Message
        {
            BookingId = booking.BookingId, CustomerId = booking.CustomerId, StaffId = booking.StaffId!.Value,
            SenderType = side, MessageText = text.Trim(), SentAt = DateTime.Now, IsRead = false,
        };
        _db.Messages.Add(message);
        _db.SaveChanges();
        return message;
    }

    public int UnreadFor(Support.Auth.Authenticatable me) =>
        me is Models.Customer c
            ? _db.Messages.Count(m => m.CustomerId == c.CustomerId && m.SenderType == "Staff" && !m.IsRead)
            : _db.Messages.Count(m => m.StaffId == me.AuthIdentifier && m.SenderType == "Customer" && !m.IsRead
                                      && m.Booking.StaffId == me.AuthIdentifier);   
}
