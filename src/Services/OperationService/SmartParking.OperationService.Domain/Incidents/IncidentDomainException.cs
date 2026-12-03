namespace SmartParking.OperationService.Domain.Incidents;

/// <summary>
/// Represents a domain invariant violation in incident, violation review, slot override, or conflict recovery workflows.
/// </summary>
public sealed class IncidentDomainException(int statusCode, string code, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
}
