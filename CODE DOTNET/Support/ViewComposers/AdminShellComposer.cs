
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc;
using TruckLink.Data;
using TruckLink.Models;
using TruckLink.Support.Auth;

namespace TruckLink.Support.ViewComposers;






public class AdminShellComposer : IActionFilter
{
    private readonly AuthManager _auth;
    private readonly AppDbContext _db;

    public AdminShellComposer(AuthManager auth, AppDbContext db) { _auth = auth; _db = db; }

    public void OnActionExecuting(ActionExecutingContext context) { }

    
    public void OnActionExecuted(ActionExecutedContext context)
    {
        if (context.Controller is not Controller controller) return;
        var path = context.HttpContext.Request.Path.Value ?? "";
        var isStaff = path == "/staff" || path.StartsWith("/staff/");
        var isAdmin = path == "/admin" || path.StartsWith("/admin/");
        if (!isStaff && !isAdmin) return;

        var area = isStaff ? "staff" : "admin";
        var user = _auth.User(area);

        controller.ViewData["shellArea"] = area;
        controller.ViewData["shellUser"] = user;
        controller.ViewData["shellRole"] = area == "staff" ? (user as Staff)?.JobTitle : (user as Admin)?.AdminRole;
        
        controller.ViewData["pendingCount"] = area == "admin" ? _db.Bookings.Count(b => b.BookingStatus == "Pending") : null;
        
        controller.ViewData["noticeCount"] = area == "staff" && user is Staff s
            ? Announcement.ScopeUnread(_db.Announcements).Count(a => a.StaffId == s.StaffId)
            : null;
    }
}
