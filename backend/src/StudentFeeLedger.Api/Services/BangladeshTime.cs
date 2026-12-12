namespace StudentFeeLedger.Api.Services;

/// <summary>
/// Centralised Asia/Dhaka (UTC+6) handling. Never depends on the server local timezone.
/// </summary>
public static class BangladeshTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(6);

    // Fixed offset zone: Bangladesh has had no DST since 2009.
    private static readonly TimeZoneInfo DhakaZone = TryFindZone();

    private static TimeZoneInfo TryFindZone()
    {
        foreach (var id in new[] { "Asia/Dhaka", "Bangladesh Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }

        // Fallback: fixed UTC+6 (correct for all modern dates).
        return TimeZoneInfo.CreateCustomTimeZone("BDT-Fixed", Offset, "Bangladesh Standard Time", "Bangladesh Standard Time");
    }

    /// <summary>Converts a UTC instant to Dhaka wall-clock time (Kind Unspecified).</summary>
    public static DateTime ToDhaka(DateTime utc)
    {
        var utcUtc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utcUtc, DhakaZone);
    }

    /// <summary>Converts a Dhaka wall-clock date/time to UTC.</summary>
    public static DateTime DhakaToUtc(DateTime dhakaWallClock)
    {
        var unspecified = DateTime.SpecifyKind(dhakaWallClock, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(unspecified, DhakaZone);
    }

    /// <summary>UTC start-of-day boundary for a Dhaka calendar date (inclusive).</summary>
    public static DateTime StartOfDhakaDayUtc(DateOnly date) =>
        DhakaToUtc(date.ToDateTime(TimeOnly.MinValue));

    /// <summary>UTC exclusive end boundary for a Dhaka calendar date.</summary>
    public static DateTime EndOfDhakaDayUtc(DateOnly date) =>
        StartOfDhakaDayUtc(date.AddDays(1));
}
