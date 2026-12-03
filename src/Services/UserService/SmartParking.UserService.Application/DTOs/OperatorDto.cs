namespace UserService.Application.DTOs;

public sealed record OperatorDto(Guid Id, string FullName, string Email, string Role,
    string Status, Guid CreatedBy, Guid[] SiteIds, Guid? DeliveryId=null, string DeliveryStatus="pending");