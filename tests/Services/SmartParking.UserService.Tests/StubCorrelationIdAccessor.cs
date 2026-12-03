using UserService.Application.Common.Interfaces.Services;

namespace SmartParking.UserService.Tests;

internal sealed class StubCorrelationIdAccessor(string correlationId) : ICorrelationIdAccessor
{
    public string? CorrelationId { get; } = correlationId;
}