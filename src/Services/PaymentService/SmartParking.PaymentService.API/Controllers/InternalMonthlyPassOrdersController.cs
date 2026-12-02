using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.PaymentService.API.Authentication;
using SmartParking.PaymentService.Application.DTOs.PassPlans;
using SmartParking.PaymentService.Application.DTOs.Payments;
using SmartParking.PaymentService.Application.Usecase.CreatePaymentOrder;
using SmartParking.PaymentService.Domain.Enums;

namespace SmartParking.PaymentService.API.Controllers;

[ApiController]
[Authorize(Policy = OperationsServiceAuthentication.MonthlyPassOrderCreationPolicy)]
[Route("internal/monthly-pass-orders")]
public sealed class InternalMonthlyPassOrdersController(IMediator mediator, IHostEnvironment environment) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(
        CreateMonthlyPassOrderRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? request.IdempotencyKey : idempotencyKey;
        if (request.TenantId == Guid.Empty || request.SiteId == Guid.Empty || request.SubscriptionId == Guid.Empty ||
            request.AccountId == Guid.Empty || string.IsNullOrWhiteSpace(request.LicensePlate) ||
            request.LicensePlate.Length > 50 || request.Amount <= 0 || request.Currency != "VND" ||
            request.PaymentHoldMinutes is < 1 or > 1440 ||
            string.IsNullOrWhiteSpace(key) || key.Length > 128)
            return BadRequest(new { success = false, errorCode = "VALIDATION_ERROR", message = "Monthly pass order details are invalid." });
        if (request.DemoPurchase && !environment.IsDevelopment()) return NotFound();
        var amount = request.DemoPurchase ? 2000m : request.Amount;
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(request.PaymentHoldMinutes);

        var command = new CreatePaymentOrderCommand(new CreatePaymentOrderRequestDto(
            request.TenantId, request.SiteId, request.SubscriptionId, ReferenceType.MONTHLY_PASS,
            amount, request.AccountId, key, request.LicensePlate, expiresAt,
            OrderType.MONTHLY_PASS_FEE));
        var result = await mediator.Send(command, ct);
        return Ok(new { success = true, data = result });
    }

}
