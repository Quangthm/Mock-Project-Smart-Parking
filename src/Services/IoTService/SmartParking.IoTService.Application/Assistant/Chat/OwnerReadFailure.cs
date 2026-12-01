namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed class OwnerReadFailure(string code) : Exception { public string Code { get; } = code; }
