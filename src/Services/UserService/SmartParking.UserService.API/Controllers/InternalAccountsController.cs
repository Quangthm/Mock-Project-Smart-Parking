using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserService.API.Common;
using UserService.Application.Usecase.IdentityAccess.Queries;

namespace UserService.API.Controllers;

/// <summary>
/// Internal service-to-service endpoint resolving an Account ID to its owning User ID and display name.
/// </summary>
[ApiController, AllowAnonymous, Route("internal/accounts"), ServiceFilter(typeof(VehicleBindingKeyFilter))]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalAccountsController(IMediator mediator) : ControllerBase
{
    [HttpGet("{accountId:guid}/identity")]
    public async Task<IActionResult> GetIdentity(Guid accountId, CancellationToken ct)
    {
        var result = await mediator.Send(new GetAccountIdentityQuery(accountId), ct);
        return result is null
            ? ApiResponseFactory.Error("ACCOUNT_NOT_FOUND", "Account was not found.", StatusCodes.Status404NotFound).ToActionResult()
            : ApiResponseFactory.Success(result).ToActionResult();
    }
}
