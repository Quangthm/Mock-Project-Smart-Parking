using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartParking.PaymentService.API.Authentication;
using SmartParking.PaymentService.Application.DTOs.PassPlans;
using SmartParking.PaymentService.Application.Usecase.PassPlans;

namespace SmartParking.PaymentService.API.Controllers;

[ApiController]
[Authorize(Policy = OperationsServiceAuthentication.MonthlyPassLatePaymentReconciliationPolicy)]
[Route("internal/monthly-pass-reconciliations")]
public sealed class InternalMonthlyPassReconciliationsController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Reconcile(ReconcileLateMonthlyPassPaymentRequest request, CancellationToken ct)
    {
        if (request.SubscriptionId == Guid.Empty || request.PaymentOrderId == Guid.Empty ||
            request.PaymentTransactionId == Guid.Empty || request.TenantId == Guid.Empty ||
            request.SiteId == Guid.Empty || request.AccountId == Guid.Empty)
            return BadRequest(new { success = false, errorCode = "VALIDATION_ERROR", message = "Late monthly pass payment details are invalid." });

        var result = await mediator.Send(new ReconcileLateMonthlyPassPaymentCommand(request), ct);
        return Ok(new { success = true, data = result });
    }
}
