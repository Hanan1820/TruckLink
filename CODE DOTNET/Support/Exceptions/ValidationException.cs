
namespace TruckLink.Support.Exceptions;


public class ValidationException : Exception
{
    public Dictionary<string, string[]> Errors { get; }

    public ValidationException(Dictionary<string, string[]> errors) : base(errors.Values.FirstOrDefault()?.FirstOrDefault() ?? "The given data was invalid.")
    {
        Errors = errors;
    }

    
    public static ValidationException WithMessages(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = new[] { message } });
}
