
using TruckLink.Data;
using TruckLink.Models;
using TruckLink.Support.Mail;

namespace TruckLink.Support.Services;





public class Notifier
{
    private readonly AppDbContext _db;
    private readonly Mailer _mail;

    public Notifier(AppDbContext db, Mailer mail) { _db = db; _mail = mail; }

    
    public Announcement Customer(Models.Customer customer, string type, string title, string content, int? adminId = null, DateTime? sentAt = null) =>
        Send(customerId: customer.CustomerId, staffId: null, customer.Email, type, title, content, adminId, sentAt);

    public Announcement Staff(Models.Staff staff, string type, string title, string content, int? adminId = null, DateTime? sentAt = null) =>
        Send(customerId: null, staffId: staff.StaffId, staff.Email, type, title, content, adminId, sentAt);

    private Announcement Send(int? customerId, int? staffId, string email, string type, string title, string content, int? adminId, DateTime? sentAt)
    {
        var announcement = new Announcement
        {
            CustomerId = customerId, StaffId = staffId,
            AdminId = adminId,
            AnnouncementType = type,
            Title = title,
            Content = content,
            SentAt = sentAt ?? DateTime.Now,
            IsRead = false,
        };
        _db.Announcements.Add(announcement);   
        _db.SaveChanges();
        _mail.Raw(content, email, "TruckLink - " + title);   
        return announcement;
    }
}
