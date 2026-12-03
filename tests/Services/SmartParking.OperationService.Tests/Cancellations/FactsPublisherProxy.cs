using System.Reflection;
using SmartParking.OperationService.Application.Reservations;

namespace SmartParking.OperationService.Tests.Cancellations;

internal class FactsPublisherProxy : DispatchProxy
{
    public List<(string Method, object Payload)> Calls { get; } = [];

    public IReservationFactsPublisher Target => (IReservationFactsPublisher)(object)this;

    public static FactsPublisherProxy Create() =>
        (FactsPublisherProxy)(object)Create<IReservationFactsPublisher, FactsPublisherProxy>();

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod is not null && args is { Length: > 0 } && args[0] is not null)
            Calls.Add((targetMethod.Name, args[0]!));
        return Task.CompletedTask;
    }
}
