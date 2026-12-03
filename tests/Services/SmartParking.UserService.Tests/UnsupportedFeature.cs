using System.Reflection;

namespace SmartParking.UserService.Tests;

public class UnsupportedFeature : DispatchProxy
{
    public static T Create<T>() where T : class => Create<T, UnsupportedFeature>();
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        throw new NotSupportedException($"Configure the {targetMethod?.DeclaringType?.Name} fixture before using this feature.");
}