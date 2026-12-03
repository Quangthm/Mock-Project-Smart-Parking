using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserService.Application.DTOs;
using UserService.Application.Usecase.Management;

namespace UserService.API.Controllers;

[ApiController, Route("api/users"), Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class UsersController(IMediator mediator) : ControllerBase
{
    private string? IdempotencyKey => Request.Headers["Idempotency-Key"].FirstOrDefault();

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] UserSearchDto query, CancellationToken ct) =>
        Ok(new { success = true, data = await mediator.Send(new ListUsersQuery(query), ct) });

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        Ok(new { success = true, data = await mediator.Send(new GetManagedUserQuery(id), ct) });

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, UserStatusActionRequest body,
        CancellationToken ct) =>
        Ok(new { success = true, data = await mediator.Send(
            new SetManagedUserStatusCommand(id, body, IdempotencyKey), ct) });

    [HttpPatch("{id:guid}/accounts/{accountId:guid}/status")]
    public async Task<IActionResult> SetAccountStatus(Guid id, Guid accountId,
        AccountStatusActionRequest body, CancellationToken ct) =>
        Ok(new { success = true, data = await mediator.Send(
            new SetManagedAccountStatusCommand(id, accountId, body, IdempotencyKey), ct) });

    [HttpPost]
    [Authorize(Roles = "owner")]
    public async Task<IActionResult> CreateOperator(CreateOperatorDto body, CancellationToken ct)
    {
        var result = await mediator.Send(new CreateOperatorCommand(body), ct);
        return StatusCode(201, new { success = true, data = result });
    }
}