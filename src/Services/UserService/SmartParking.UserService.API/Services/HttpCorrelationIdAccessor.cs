using UserService.Application.Common.Interfaces.Services;

namespace UserService.API.Services;

public sealed class HttpCorrelationIdAccessor(IHttpContextAccessor accessor) : ICorrelationIdAccessor
{
    public string? CorrelationId => accessor.HttpContext?.TraceIdentifier;
}