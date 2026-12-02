using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.OperationService.API.Authentication;
using SmartParking.OperationService.Application.Usecase.ParkingSessions.Queries.InternalParkingHistory;

namespace SmartParking.OperationService.API.Controllers;

[ApiController]
[Route("internal/parking-sessions")]
[Authorize(Policy = UserServiceParkingHistoryAuthentication.Scheme)]
public sealed class InternalParkingHistoryController(IMediator mediator) : ControllerBase
{
    [HttpPost("history:read")]
    public Task<IReadOnlyList<InternalParkingHistorySession>> Read(
        [FromBody] InternalParkingHistoryRequest request,
        CancellationToken ct) =>
        mediator.Send(new ReadInternalParkingHistoryQuery(request), ct);
}
