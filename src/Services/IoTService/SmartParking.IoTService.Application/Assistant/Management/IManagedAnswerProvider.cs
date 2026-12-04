using SmartParking.IoTService.Application.Assistant.Knowledge;
namespace SmartParking.IoTService.Application.Assistant.Management;
public interface IManagedAnswerProvider
{
    Task<GroundedReply> GenerateAsync(string provider, string model, string secret, string message, CancellationToken ct);
    Task<GroundedReply> KnowledgeAsync(string message, CancellationToken ct);
}
