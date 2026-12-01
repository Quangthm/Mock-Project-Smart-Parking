namespace SmartParking.IoTService.API.Http;

internal sealed class ChatExecutionLease(SemaphoreSlim slots) : IDisposable
{
    private int disposed;
    public void Dispose() { if (Interlocked.Exchange(ref disposed, 1) == 0) slots.Release(); }
}
