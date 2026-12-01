namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record SearchOrigin(decimal? Latitude, decimal? Longitude, string? Source)
{
    public bool Valid => Latitude is >= -90 and <= 90 && Longitude is >= -180 and <= 180 &&
        Source is "gps" or "manual" or "history";
    public override string ToString() => "[SEARCH ORIGIN REDACTED]";
}
