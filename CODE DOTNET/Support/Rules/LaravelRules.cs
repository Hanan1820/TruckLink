
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TruckLink.Data;

namespace TruckLink.Support.Rules;




[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public class InAttribute : ValidationAttribute
{
    private readonly string[] _values;
    public InAttribute(params string[] values) { _values = values; }
    public override bool IsValid(object? value) => value == null || _values.Contains(Convert.ToString(value, CultureInfo.InvariantCulture));
    public override string FormatErrorMessage(string name) => $"The selected {name} is invalid.";
}


[AttributeUsage(AttributeTargets.Property)]
public class InConfigAttribute : ValidationAttribute
{
    private readonly string _key;
    public InConfigAttribute(string configKey) { _key = configKey; }
    protected override ValidationResult? IsValid(object? value, ValidationContext ctx)
    {
        if (value == null) return ValidationResult.Success;
        var cfg = (IConfiguration)ctx.GetService(typeof(IConfiguration))!;
        var list = cfg.GetSection(_key).Get<string[]>() ?? Array.Empty<string>();
        return list.Contains(Convert.ToString(value)) ? ValidationResult.Success
            : new ValidationResult($"The selected {ctx.DisplayName} is invalid.", new[] { ctx.MemberName! });
    }
}


[AttributeUsage(AttributeTargets.Property)]
public class ExistsAttribute : ValidationAttribute
{
    public ExistsAttribute(string table, string column) { Table = table; Column = column; }
    public string Table { get; }
    public string Column { get; }
    public string? WhereColumn { get; set; }
    public string? WhereValue { get; set; }
    public string? WhereColumn2 { get; set; }
    public string? WhereValue2 { get; set; }

    protected override ValidationResult? IsValid(object? value, ValidationContext ctx)
    {
        if (value == null) return ValidationResult.Success;
        var db = (AppDbContext)ctx.GetService(typeof(AppDbContext))!;
        var sql = $"SELECT 1 AS Value FROM [{Table}] WHERE [{Column}] = {{0}}";
        var args = new List<object?> { value };
        if (WhereColumn != null) { sql += $" AND [{WhereColumn}] = {{{args.Count}}}"; args.Add(WhereValue); }
        if (WhereColumn2 != null) { sql += $" AND [{WhereColumn2}] = {{{args.Count}}}"; args.Add(WhereValue2); }
        var exists = db.Database.SqlQueryRaw<int>(sql, args.ToArray()).Any();
        return exists ? ValidationResult.Success
            : new ValidationResult($"The selected {ctx.DisplayName} is invalid.", new[] { ctx.MemberName! });
    }
}


[AttributeUsage(AttributeTargets.Property)]
public class UniqueAttribute : ValidationAttribute
{
    public UniqueAttribute(string table, string column, string idColumn) { Table = table; Column = column; IdColumn = idColumn; }
    public string Table { get; }
    public string Column { get; }
    public string IdColumn { get; }
    public string? IgnoreIdProperty { get; set; }
    public string? Message { get; set; }

    protected override ValidationResult? IsValid(object? value, ValidationContext ctx)
    {
        if (value == null) return ValidationResult.Success;
        var db = (AppDbContext)ctx.GetService(typeof(AppDbContext))!;
        var ignore = IgnoreIdProperty == null ? null : ctx.ObjectType.GetProperty(IgnoreIdProperty)?.GetValue(ctx.ObjectInstance);
        var sql = $"SELECT 1 AS Value FROM [{Table}] WHERE [{Column}] = {{0}}" + (ignore != null ? $" AND [{IdColumn}] <> {{1}}" : "");
        var taken = db.Database.SqlQueryRaw<int>(sql, ignore != null ? new[] { value, ignore } : new[] { value }).Any();
        return taken ? new ValidationResult(Message ?? $"The {ctx.DisplayName} has already been taken.", new[] { ctx.MemberName! })
            : ValidationResult.Success;
    }
}


[AttributeUsage(AttributeTargets.Property)]
public class AcceptedAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) =>
        value is true || (value is string s && new[] { "on", "yes", "1", "true" }.Contains(s.ToLowerInvariant()));
    public override string FormatErrorMessage(string name) => $"The {name} must be accepted.";
}


[AttributeUsage(AttributeTargets.Property)]
public class GreaterThanAttribute : ValidationAttribute
{
    private readonly double _min;
    public GreaterThanAttribute(double min) { _min = min; }
    public override bool IsValid(object? value) => value == null || Convert.ToDouble(value, CultureInfo.InvariantCulture) > _min;
    public override string FormatErrorMessage(string name) => $"The {name} must be greater than {_min}.";
}


[AttributeUsage(AttributeTargets.Property)]
public class DateFormatAttribute : ValidationAttribute
{
    private readonly string _format;
    public DateFormatAttribute(string netFormat) { _format = netFormat; }   
    public override bool IsValid(object? value) =>
        value == null || (value is string s && (s == "" || DateTime.TryParseExact(s, _format, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)));
    public override string FormatErrorMessage(string name) => $"The {name} does not match the format {_format}.";
}


[AttributeUsage(AttributeTargets.Property)]
public class RelativeToTodayAttribute : ValidationAttribute
{
    public enum Mode { BeforeOrEqual, AfterOrEqual }
    private readonly Mode _mode;
    public RelativeToTodayAttribute(Mode mode) { _mode = mode; }
    public override bool IsValid(object? value)
    {
        if (value == null) return true;
        var d = value is DateTime dt ? dt.Date : DateTime.Parse(Convert.ToString(value)!, CultureInfo.InvariantCulture).Date;
        return _mode == Mode.BeforeOrEqual ? d <= DateTime.Today : d >= DateTime.Today;
    }
    public override string FormatErrorMessage(string name) =>
        _mode == Mode.BeforeOrEqual ? $"The {name} must be a date before or equal to today." : $"The {name} cannot be in the past.";
}


[AttributeUsage(AttributeTargets.Property)]
public class StrongPasswordAttribute : ValidationAttribute
{
    public override bool IsValid(object? value)
    {
        if (value is not string p) return true;
        return p.Length >= 8 && Regex.IsMatch(p, "[a-z]") && Regex.IsMatch(p, "[A-Z]") && Regex.IsMatch(p, "[0-9]") && Regex.IsMatch(p, @"[^A-Za-z0-9]");
    }
    public override string FormatErrorMessage(string name) =>
        $"The {name} must be at least 8 characters and contain upper and lower case letters, a number and a symbol.";
}


[AttributeUsage(AttributeTargets.Property)]
public class ImageFileAttribute : ValidationAttribute
{
    public int MaxKb { get; set; } = 10240;
    public string[] Mimes { get; set; } = { ".jpg", ".jpeg", ".png" };
    public string? MimesMessage { get; set; }
    public string? MaxMessage { get; set; }
    protected override ValidationResult? IsValid(object? value, ValidationContext ctx)
    {
        IEnumerable<Microsoft.AspNetCore.Http.IFormFile> files = value switch
        {
            Microsoft.AspNetCore.Http.IFormFile f => new[] { f },
            IEnumerable<Microsoft.AspNetCore.Http.IFormFile> l => l,
            _ => Array.Empty<Microsoft.AspNetCore.Http.IFormFile>(),
        };
        foreach (var f in files)
        {
            if (!Mimes.Contains(Path.GetExtension(f.FileName).ToLowerInvariant()))
                return new ValidationResult(MimesMessage ?? "Photos must be JPG or PNG.", new[] { ctx.MemberName! });
            if (f.Length > MaxKb * 1024L)
                return new ValidationResult(MaxMessage ?? "Each photo can be up to 10 MB.", new[] { ctx.MemberName! });
        }
        return ValidationResult.Success;
    }
}
