using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using StackExchange.Redis;

namespace StudentFeeLedger.Api.Services;

/// <summary>
/// Cache-aside store backed by Redis, with an in-process fallback so the API keeps working
/// if Redis is temporarily unavailable. Redis is used for hot, read-heavy catalogue data.
/// </summary>
public class CacheService : ICacheService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IConnectionMultiplexer? _redis;
    private readonly IMemoryCache _memory;
    private readonly ILogger<CacheService> _logger;

    public CacheService(IConnectionMultiplexer? redis, IMemoryCache memory, ILogger<CacheService> logger)
    {
        _redis = redis;
        _memory = memory;
        _logger = logger;
    }

    public async Task<T?> GetAsync<T>(string key)
    {
        if (_redis is not null)
        {
            try
            {
                var db = _redis.GetDatabase();
                var value = await db.StringGetAsync(key);
                if (value.HasValue)
                {
                    return JsonSerializer.Deserialize<T>((string)value!, JsonOptions);
                }
                return default;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis GET failed for {Key}; falling back to in-memory cache.", key);
            }
        }

        return _memory.TryGetValue(key, out T? cached) ? cached : default;
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan ttl)
    {
        if (_redis is not null)
        {
            try
            {
                var db = _redis.GetDatabase();
                var json = JsonSerializer.Serialize(value, JsonOptions);
                await db.StringSetAsync(key, json, ttl);
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis SET failed for {Key}; using in-memory cache.", key);
            }
        }

        _memory.Set(key, value, ttl);
    }

    public async Task RemoveAsync(string key)
    {
        if (_redis is not null)
        {
            try
            {
                await _redis.GetDatabase().KeyDeleteAsync(key);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis DEL failed for {Key}.", key);
            }
        }

        _memory.Remove(key);
    }
}
