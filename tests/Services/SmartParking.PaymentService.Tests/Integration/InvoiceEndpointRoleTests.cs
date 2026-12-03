using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using SmartParking.PaymentService.API.Controllers;

namespace SmartParking.PaymentService.Tests.Integration;

public sealed class InvoiceEndpointRoleTests
{
    [Theory]
    [InlineData(nameof(InvoicesController.GetMyHistory), "driver", true)]
    [InlineData(nameof(InvoicesController.DownloadInvoicePdf), "driver", true)]
    [InlineData(nameof(InvoicesController.GetMyHistory), "DRIVER", true)]
    [InlineData(nameof(InvoicesController.DownloadInvoicePdf), "DRIVER", true)]
    [InlineData(nameof(InvoicesController.GetMyHistory), "owner", false)]
    [InlineData(nameof(InvoicesController.DownloadInvoicePdf), "owner", false)]
    public async Task InvoiceEndpointsUseExpectedRoleGate(string action, string role, bool allowed)
    {
        using var services = new ServiceCollection().AddLogging().AddAuthorization().BuildServiceProvider();
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider.GetRequiredService<IAuthorizationPolicyProvider>();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();
        var attributes = typeof(InvoicesController).GetMethod(action)!.GetCustomAttributes<AuthorizeAttribute>();
        var policy = await AuthorizationPolicy.CombineAsync(provider, attributes);
        Assert.NotNull(policy);
        var identity = new ClaimsIdentity([new Claim("role", role)], "test", "sub", "role");
        var result = await authorization.AuthorizeAsync(new ClaimsPrincipal(identity), null, policy.Requirements);
        Assert.Equal(allowed, result.Succeeded);
    }
}
