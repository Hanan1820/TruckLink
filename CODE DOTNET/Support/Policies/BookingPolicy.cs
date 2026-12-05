
using Microsoft.AspNetCore.Authorization;
using TruckLink.Models;

namespace TruckLink.Support.Policies;


public enum PolicyResponse { Allow, Deny, NotFound }






public class BookingPolicy
{
    
    public PolicyResponse View(Models.Customer customer, Booking booking) =>
        Owns(customer, booking) ? PolicyResponse.Allow : PolicyResponse.NotFound;

    
    public bool Cancel(Models.Customer customer, Booking booking) => Owns(customer, booking) && booking.CanBeCancelled();

    
    public bool Update(Models.Customer customer, Booking booking) => Owns(customer, booking) && booking.CanBeUpdated();

    
    public bool Review(Models.Customer customer, Booking booking) => Owns(customer, booking) && booking.CanBeReviewed();

    private static bool Owns(Models.Customer customer, Booking booking) => booking.CustomerId == customer.CustomerId;
}
