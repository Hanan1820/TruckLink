
using Microsoft.Extensions.Caching.Memory;

namespace TruckLink.Support.Helpers;


public class RateLimiter
{
    private readonly IMemoryCache _cache;
    public RateLimiter(IMemoryCache cache) => _cache = cache;

    private record Entry(int Hits, DateTime ExpiresAt);

    public bool TooManyAttempts(string key, int maxAttempts) => _cache.TryGetValue(key, out Entry? e) && e!.Hits >= maxAttempts;

    public void Hit(string key, int decaySeconds = 60)
    {
        var existing = _cache.TryGetValue(key, out Entry? e) ? e! : null;
        var expires = existing?.ExpiresAt ?? DateTime.Now.AddSeconds(decaySeconds);
        _cache.Set(key, new Entry((existing?.Hits ?? 0) + 1, expires), expires);
    }

    public int AvailableIn(string key) => _cache.TryGetValue(key, out Entry? e) ? Math.Max(0, (int)Math.Ceiling((e!.ExpiresAt - DateTime.Now).TotalSeconds)) : 0;

    public void Clear(string key) => _cache.Remove(key);
}
