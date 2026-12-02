using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.PaymentService.API.Authentication;
using SmartParking.PaymentService.Application.DTOs.Tariffs;
using SmartParking.PaymentService.Application.Usecase.Tariffs;

namespace SmartParking.PaymentService.API.Controllers;

[Authorize(Policy = UserJwtAuthentication.OwnerLotManagementPolicy)]
[ApiController]
[Route("api/v1/pricing/lots/{siteId:guid}/tariffs")]
public sealed class LotTariffsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSiteTariffs(
        Guid siteId,
        [FromQuery] string? vehicleType,
        [FromQuery] DateTimeOffset? at,
        CancellationToken ct)
    {
        var result = await mediator.Send(new GetSiteTariffsQuery(siteId, vehicleType, at), ct);
        return Ok(new
        {
            success = true,
            data = result
        });
    }

    [HttpPut("{vehicleType}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpsertSiteTariff(
        Guid siteId,
        string vehicleType,
        [FromBody] UpsertSiteTariffRequest request,
        CancellationToken ct)
    {
        var result = await mediator.Send(new UpsertSiteTariffCommand(siteId, vehicleType, request), ct);
        return Ok(new
        {
            success = true,
            data = result
        });
    }

    [HttpGet("{vehicleType}/revisions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSiteTariffRevisions(
        Guid siteId,
        string vehicleType,
        CancellationToken ct)
    {
        var result = await mediator.Send(new GetSiteTariffRevisionsQuery(siteId, vehicleType), ct);
        return Ok(new
        {
            success = true,
            data = result
        });
    }
}
