using System.Diagnostics;
using MediatR;
namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed class ChatBudget(ChatOptions options)
{
    private readonly Stopwatch elapsed = Stopwatch.StartNew();
    public TimeSpan Remaining => TimeSpan.FromMilliseconds(Math.Max(1, options.DeadlineMilliseconds - elapsed.ElapsedMilliseconds));
}
