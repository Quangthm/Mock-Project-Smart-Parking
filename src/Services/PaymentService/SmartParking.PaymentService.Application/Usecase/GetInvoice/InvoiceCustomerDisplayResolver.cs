using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Application.Common.Mappings;
using SmartParking.PaymentService.Application.DTOs.Invoices;
using SmartParking.PaymentService.Domain.Entities;

namespace SmartParking.PaymentService.Application.Usecase.GetInvoice;

internal static class InvoiceCustomerDisplayResolver
{
    public static async Task<CustomerInvoiceResponseDto> MapWithDisplayNameAsync(
        Invoice invoice,
        PaymentOrder? order,
        IUserIdentityLookupPort? userIdentityPort,
        CancellationToken ct)
    {
        var displayName = await ResolveMissingDisplayNameAsync(invoice, order, userIdentityPort, cache: null, ct);
        return InvoiceDtoMapper.MapToDto(invoice, order, displayName);
    }

    public static async Task<List<CustomerInvoiceResponseDto>> MapPageWithDisplayNamesAsync(
        IReadOnlyList<Invoice> invoices,
        IUserIdentityLookupPort? userIdentityPort,
        CancellationToken ct)
    {
        var cache = new Dictionary<Guid, string?>();
        var results = new List<CustomerInvoiceResponseDto>(invoices.Count);

        foreach (var invoice in invoices)
        {
            var displayName = await ResolveMissingDisplayNameAsync(invoice, invoice.PaymentOrder, userIdentityPort, cache, ct);
            results.Add(InvoiceDtoMapper.MapToDto(invoice, invoice.PaymentOrder, displayName));
        }

        return results;
    }

    public static async Task<string?> ResolveDisplayNameForAccountAsync(
        Guid? accountId,
        IUserIdentityLookupPort? userIdentityPort,
        CancellationToken ct)
    {
        if (!accountId.HasValue || accountId.Value == Guid.Empty || userIdentityPort is null)
        {
            return null;
        }

        var identity = await userIdentityPort.GetByAccountIdAsync(accountId.Value, ct);
        return string.IsNullOrWhiteSpace(identity?.FullName) ? null : identity.FullName.Trim();
    }

    private static async Task<string?> ResolveMissingDisplayNameAsync(
        Invoice invoice,
        PaymentOrder? order,
        IUserIdentityLookupPort? userIdentityPort,
        Dictionary<Guid, string?>? cache,
        CancellationToken ct)
    {
        var existing = invoice.PricingSnapshot?.DisplayName;
        if (!string.IsNullOrWhiteSpace(existing))
        {
            return existing;
        }

        var accountId = invoice.PricingSnapshot?.AccountId ?? order?.AccountId;
        if (!accountId.HasValue || accountId.Value == Guid.Empty || userIdentityPort is null)
        {
            return null;
        }

        if (cache is not null && cache.TryGetValue(accountId.Value, out var cached))
        {
            return cached;
        }

        var resolved = await ResolveDisplayNameForAccountAsync(accountId, userIdentityPort, ct);
        if (cache is not null)
        {
            cache[accountId.Value] = resolved;
        }

        return resolved;
    }
}
