using System.Reflection;

namespace SmartParking.OperationService.Tests.Incidents;

public class IncidentTestProxy : DispatchProxy
{
    public Func<string, object?[], object?> Call { get; set; } = null!;

    public static T Create<T>(Func<string, object?[], object?> call) where T : class
    {
        var proxy = Create<T, IncidentTestProxy>();
        ((IncidentTestProxy)(object)proxy).Call = call;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? target, object?[]? args)
    {
        if (target?.Name == nameof(IAsyncDisposable.DisposeAsync))
            return ValueTask.CompletedTask;
        return Call(target!.Name, args ?? []);
    }
}
