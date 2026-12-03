namespace SmartParking.OperationService.Application.Discovery;

public sealed record CandidateSlot(Guid SlotId, bool? Eligible, bool? FixedBackup);
