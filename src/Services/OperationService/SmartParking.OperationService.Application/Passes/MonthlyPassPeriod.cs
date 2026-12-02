namespace SmartParking.OperationService.Application.Passes;

public static class MonthlyPassPeriod
{
    public static DateTimeOffset End(DateTimeOffset startsAt, string timeZoneId)
    {
        var timeZone = ResolveTimeZone(timeZoneId);
        var localStart = TimeZoneInfo.ConvertTime(startsAt, timeZone);
        var localEnd = DateTime.SpecifyKind(localStart.DateTime.AddMonths(1), DateTimeKind.Unspecified);
        return new DateTimeOffset(localEnd, timeZone.GetUtcOffset(localEnd)).ToUniversalTime();
    }

    private static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId); }
        catch (TimeZoneNotFoundException) when (TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out var windowsId))
        { return TimeZoneInfo.FindSystemTimeZoneById(windowsId); }
    }
}
