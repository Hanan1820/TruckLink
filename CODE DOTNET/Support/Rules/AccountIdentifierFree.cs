
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using TruckLink.Data;
using TruckLink.Models;

namespace TruckLink.Support.Rules;








[AttributeUsage(AttributeTargets.Property)]
public class AccountIdentifierFree : ValidationAttribute
{
    public const string DefaultMessage = "Another account already uses this :label.";

    private readonly string _column;

    public AccountIdentifierFree(string column, string message = DefaultMessage)
    {
        _column = column;
        Message = message;
    }

    public string Message { get; }

    
    public string? IgnoreProperty { get; set; } = "Record";

    public static string Normalise(string column, string? value) =>
        column == "email" ? (value ?? "").Trim().ToLowerInvariant() : TruckLinkPhone.Canonical(value);

    
    protected override ValidationResult? IsValid(object? value, ValidationContext ctx)
    {
        var db = (AppDbContext)ctx.GetService(typeof(AppDbContext))!;
        var v = Normalise(_column, value as string);
        var ignore = IgnoreProperty == null ? null : ctx.ObjectType.GetProperty(IgnoreProperty)?.GetValue(ctx.ObjectInstance);

        
        int? ignoreCustomer = (ignore as Customer)?.CustomerId, ignoreStaff = (ignore as Staff)?.StaffId, ignoreAdmin = (ignore as Admin)?.AdminId;
        var taken = _column == "email"
            ? db.Customers.Any(x => x.Email == v && x.CustomerId != ignoreCustomer)
              || db.Staff.Any(x => x.Email == v && x.StaffId != ignoreStaff)
              || db.Admins.Any(x => x.Email == v && x.AdminId != ignoreAdmin)
            : db.Customers.Any(x => x.Phone == v && x.CustomerId != ignoreCustomer)
              || db.Staff.Any(x => x.Phone == v && x.StaffId != ignoreStaff)
              || db.Admins.Any(x => x.Phone == v && x.AdminId != ignoreAdmin);

        if (!taken) return ValidationResult.Success;

        return new ValidationResult(
            Message.Replace(":label", _column == "email" ? "email address" : "phone number"),
            new[] { ctx.MemberName ?? _column });
    }
}
