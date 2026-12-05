
using Microsoft.AspNetCore.Mvc;

namespace TruckLink.Support.ViewComponents;












public class Field : ViewComponent
{
    
    public string Key { get; private set; } = "";

    public string Id { get; private set; } = "";

    public IViewComponentResult Invoke(string name, string? label = null, bool required = false, string? hint = null,
        string type = "text", object? value = null, string? id = null, string? error = null, string bag = "default",
        string? controlHtml = null, IDictionary<string, object?>? attributes = null)
    {
        
        Key = error ?? name.Replace("[]", "").Replace("[", ".").Replace("]", "").Trim('.');
        Id = id ?? Key.Replace('.', '_');
        return View("~/Views/Shared/Components/Field/Default.cshtml",
            new FieldModel(name, label, required, hint, type, value, Id, Key, bag, controlHtml, attributes ?? new Dictionary<string, object?>()));
    }
}

public record FieldModel(string Name, string? Label, bool Required, string? Hint, string Type, object? Value, string Id, string Key,
    string Bag, string? ControlHtml, IDictionary<string, object?> Attributes);
