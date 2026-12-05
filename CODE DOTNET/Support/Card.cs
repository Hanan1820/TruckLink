
using System.Globalization;
using System.Text.RegularExpressions;

namespace TruckLink.Support;






public static class Card
{
    public static string Digits(string? number) => Regex.Replace(number ?? "", @"\D", "");

    public static bool Luhn(string digits)
    {
        var sum = 0;
        var reversed = digits.Reverse().ToArray();
        for (var i = 0; i < reversed.Length; i++)
        {
            var d = reversed[i] - '0';
            if (i % 2 == 1) { d *= 2; d -= d > 9 ? 9 : 0; }
            sum += d;
        }
        return digits != "" && sum % 10 == 0;
    }

    public static string Mask(string number)
    {
        var d = Digits(number);
        return "**** **** **** " + (d.Length >= 4 ? d[^4..] : d);
    }

    
    public static string Type(string number, string? method = null)
    {
        var d = Digits(number);
        if (method == "Mada") return "Mada";
        if (Regex.IsMatch(d, "^(5[1-5]|2[2-7])")) return "Mastercard";
        return "Visa";
    }

    
    public static bool Declined(string number) => Digits(number).EndsWith("0002", StringComparison.Ordinal);

    
    
    
    
    
    public static IEnumerable<(string Field, string Message)> Validate(string requiredRule, string? holder, string? number, string? expiry, string? cvv)
    {
        if (requiredRule == "exclude") yield break;
        var req = requiredRule == "required";

        if (string.IsNullOrWhiteSpace(holder)) { if (req) yield return ("card_holder_name", "The Name on card field is required."); }
        else if (holder.Length > 100) yield return ("card_holder_name", "The Name on card must not be greater than 100 characters.");

        if (string.IsNullOrWhiteSpace(number)) { if (req) yield return ("card_number", "The Card number field is required."); }
        else
        {
            var d = Digits(number);
            if (d.Length != 16 || !Luhn(d)) yield return ("card_number", "Enter a valid 16-digit card number.");
        }

        if (string.IsNullOrWhiteSpace(expiry)) { if (req) yield return ("expiry_date", "The Expiry date field is required."); }
        else
        {
            var m = Regex.Match(expiry.Trim(), @"^(0[1-9]|1[0-2])/(\d{2})$");
            if (!m.Success) yield return ("expiry_date", "Use the MM/YY format, e.g. 08/28.");
            else
            {
                var firstOfCardMonth = new DateTime(2000 + int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), 1);
                var firstOfThisMonth = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
                if (firstOfThisMonth > firstOfCardMonth) yield return ("expiry_date", "This card has expired.");
            }
        }

        if (string.IsNullOrWhiteSpace(cvv)) { if (req) yield return ("cvv", "The CVV field is required."); }
        else if (!Regex.IsMatch(cvv, @"^\d{3,4}$")) yield return ("cvv", "The CVV must be between 3 and 4 digits.");
    }
}
