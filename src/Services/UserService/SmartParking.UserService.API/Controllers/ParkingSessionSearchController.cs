using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserService.API.Common;
using UserService.Application.Usecase.Vehicles;

namespace UserService.API.Controllers;

[ApiController]
[Authorize(Roles = "driver")]
[Route("api/me/parking-sessions")]
public sealed class ParkingSessionSearchController(IMediator mediator) : ControllerBase
{
    [HttpPost("search")]
    public async Task<IActionResult> Search(
        [FromBody] SearchOwnParkingHistoryRequest request,
        CancellationToken ct) =>
        ApiResponseFactory.Success(
            await mediator.Send(new SearchOwnParkingHistoryQuery(request), ct))
            .ToActionResult();
}
