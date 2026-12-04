namespace SmartParking.OperationService.Domain.Reservations;

public sealed record AvailabilityMeasure
{
    private AvailabilityMeasure(AvailabilityQuality quality, int? exact, int? minimum) =>
        (Quality, Exact, Minimum) = (quality, exact, minimum);

    public AvailabilityQuality Quality { get; }
    public int? Exact { get; }
    public int? Minimum { get; }
    public static AvailabilityMeasure Known(int value) => new(AvailabilityQuality.Exact, value, value);
    public static AvailabilityMeasure AtLeast(int value) => new(AvailabilityQuality.LowerBound, null, value);
    public static AvailabilityMeasure Unknown { get; } = new(AvailabilityQuality.Unknown, null, null);
    public static AvailabilityMeasure Inapplicable { get; } = new(AvailabilityQuality.Inapplicable, null, null);
}
