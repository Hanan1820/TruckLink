
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;

namespace TruckLink.Support.Helpers;





public static class DbLock
{
    public static Booking Booking(AppDbContext db, int id) =>
        db.Bookings.FromSqlRaw("SELECT * FROM bookings WITH (UPDLOCK, ROWLOCK) WHERE booking_id = {0}", id).AsTracking().First();

    public static Warehouse Warehouse(AppDbContext db, int id) =>
        db.Warehouses.FromSqlRaw("SELECT * FROM warehouses WITH (UPDLOCK, ROWLOCK) WHERE warehouse_id = {0}", id).AsTracking().First();
}
