
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace TruckLink.Support.Rules;






[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public class TruckLinkPhone : ValidationAttribute
{
    
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (!Regex.IsMatch(National(value as string), @"^5\d{8}$"))
        {
            return new ValidationResult(
                $"The {validationContext.DisplayName} must be a Saudi mobile number: 5X XXX XXXX after +966.",
                new[] { validationContext.MemberName ?? "phone" });
        }
        return ValidationResult.Success;
    }

    
    public static string National(string? value)
    {
        var digits = Regex.Replace(value ?? "", @"\D", "");
        digits = Regex.Replace(digits, @"^(00)?966", "");
        return Regex.Replace(digits, @"^0(?=5)", "");
    }

    
    public static string Canonical(string? value) => "966" + National(value);

    
    public static string Local(string? value)
    {
        var n = National(value);
        return n.Length == 9 ? n[..2] + " " + n.Substring(2, 3) + " " + n[5..] : n;
    }

    
    public static string Display(string? value) => string.IsNullOrEmpty(value) ? "" : "+966 " + Local(value);
}
