using MassTransit;

namespace SmartParking.OperationService.Persistence.Entities;

public sealed class ReservationCancellationState : SagaStateMachineInstance
{
    public Guid CorrelationId { get; set; }
    public string CurrentState { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? Outcome { get; set; }
}
