using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SmartParking.PaymentService.API.Authentication;
using SmartParking.PaymentService.API.Common;

namespace SmartParking.PaymentService.API.Authentication;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class InternalOperationsAuthorizeAttribute : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var authResult = await context.HttpContext.AuthenticateAsync(OperationsServiceAuthentication.Scheme);
        if (authResult.Succeeded && authResult.Principal is not null)
        {
            if (authResult.Principal.HasClaim("sub", "SmartParking.OperationService") &&
                authResult.Principal.HasClaim("sender", "SmartParking.OperationService") &&
                authResult.Principal.HasClaim("permission", OperationsServiceAuthentication.AppealRefundsPermission))
            {
                context.HttpContext.User = authResult.Principal;
                return;
            }

            context.Result = new PaymentApiErrorActionResult(PaymentErrorResponse.Error(
                StatusCodes.Status403Forbidden,
                "FORBIDDEN",
                "Operations service credential lacks required appeal:refunds permission."));
            return;
        }

        var cfg = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var expectedKey = cfg["Services:Key"];
        var providedKey = context.HttpContext.Request.Headers["X-Service-Key"].FirstOrDefault()
            ?? context.HttpContext.Request.Headers["X-Internal-Service-Key"].FirstOrDefault();

        if (!string.IsNullOrWhiteSpace(expectedKey) && !string.IsNullOrWhiteSpace(providedKey))
        {
            var expectedBytes = Encoding.UTF8.GetBytes(expectedKey);
            var providedBytes = Encoding.UTF8.GetBytes(providedKey);
            if (expectedBytes.Length == providedBytes.Length &&
                CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes))
            {
                return;
            }
        }

        context.Result = new PaymentApiErrorActionResult(PaymentErrorResponse.Error(
            StatusCodes.Status401Unauthorized,
            "UNAUTHENTICATED",
            "Valid Operations service credentials are required."));
    }
}
