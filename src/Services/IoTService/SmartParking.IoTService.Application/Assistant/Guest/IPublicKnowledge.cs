using MediatR;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public interface IPublicKnowledge
{
    Task<PublicKnowledge?> ReadAsync(CancellationToken ct);
}
