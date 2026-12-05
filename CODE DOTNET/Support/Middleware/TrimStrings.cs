
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;

namespace TruckLink.Support.Middleware;






public class TrimStrings
{
    
    public static readonly string[] Except = { "current_password", "password", "password_confirmation" };
}

public class TrimStringsBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        if (context.Metadata.ModelType != typeof(string)) return null;
        var simple = new SimpleTypeModelBinder(typeof(string), context.Services.GetRequiredService<ILoggerFactory>());
        return new TrimStringsBinder(simple);
    }

    private class TrimStringsBinder : IModelBinder
    {
        private readonly IModelBinder _inner;
        public TrimStringsBinder(IModelBinder inner) => _inner = inner;

        public async Task BindModelAsync(ModelBindingContext bindingContext)
        {
            await _inner.BindModelAsync(bindingContext);
            if (bindingContext.Result.IsModelSet && bindingContext.Result.Model is string s
                && !TrimStrings.Except.Contains(bindingContext.ModelName))
                bindingContext.Result = ModelBindingResult.Success(s.Trim());
        }
    }
}
