namespace SmartParking.IoTService.Application.Assistant.Guest;

// Minutes before the booked start: t >= Full -> FullRate; Partial <= t < Full -> PartialRate; t < Partial -> LateRate.
internal sealed record RefundBandTable(int Full, int Partial, int FullRate, int PartialRate, int LateRate)
{
    internal int RateFor(int minutes) => minutes >= Full ? FullRate : minutes >= Partial ? PartialRate : LateRate;
}
