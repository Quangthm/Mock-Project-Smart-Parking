namespace UserService.Application.Common.Interfaces.Services;

/// <summary>
/// Supplies a broker-free request correlation identifier to the Application layer
/// without taking a dependency on ASP.NET Core.
/// </summary>
public interface ICorrelationIdAccessor
{
    string? CorrelationId { get; }
}