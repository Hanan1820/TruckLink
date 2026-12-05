
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace TruckLink.Support.Exceptions;






public class Handler : IExceptionFilter
{
    
    
    
    public static readonly string[] DontFlash =
    {
        "current_password",
        "password",
        "password_confirmation",
        
        "card_number",
        "cvv",
    };

    private readonly ITempDataDictionaryFactory _tempFactory;
    private readonly ILogger<Handler> _log;

    public Handler(ITempDataDictionaryFactory tempFactory, ILogger<Handler> log) { _tempFactory = tempFactory; _log = log; }

    
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is ValidationException v)
        {
            var temp = _tempFactory.GetTempData(context.HttpContext);
            temp["errors"] = JsonSerializer.Serialize(v.Errors);
            var req = context.HttpContext.Request;
            if (req.HasFormContentType)
                temp["old"] = JsonSerializer.Serialize(req.Form.Keys.Where(k => !DontFlash.Contains(k) && k != "__RequestVerificationToken")
                    .ToDictionary(k => k, k => req.Form[k].ToString()));
            var back = req.Headers.Referer.ToString();
            context.Result = new RedirectResult(string.IsNullOrEmpty(back) ? "/" : back);
            context.ExceptionHandled = true;
            return;
        }
        _log.LogError(context.Exception, "Unhandled exception");
    }
}
