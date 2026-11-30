namespace SmartParking.UserService.Tests;

internal sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(DateTimeOffset.UtcNow.Ticks / 10 * 10, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
}