using MediatR;
using Microsoft.Extensions.Logging;
using SmartParking.PaymentService.Application.Common.Interfaces;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Application.DTOs.Invoices;
using SmartParking.PaymentService.Domain.Exceptions;

namespace SmartParking.PaymentService.Application.Usecase.GetInvoice;

public sealed class GetInvoiceBySessionIdQueryHandler : IRequestHandler<GetInvoiceBySessionIdQuery, CustomerInvoiceResponseDto>
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IPaymentOrderRepository _orderRepository;
    private readonly ICurrentActor _currentActor;
    private readonly ILogger<GetInvoiceBySessionIdQueryHandler> _logger;
    private readonly IUserIdentityLookupPort? _userIdentityPort;

    public GetInvoiceBySessionIdQueryHandler(
        IInvoiceRepository invoiceRepository,
        IPaymentOrderRepository orderRepository,
        ICurrentActor currentActor,
        ILogger<GetInvoiceBySessionIdQueryHandler> logger,
        IUserIdentityLookupPort? userIdentityPort = null)
    {
        _invoiceRepository = invoiceRepository;
        _orderRepository = orderRepository;
        _currentActor = currentActor;
        _logger = logger;
        _userIdentityPort = userIdentityPort;
    }

    public async Task<CustomerInvoiceResponseDto> Handle(GetInvoiceBySessionIdQuery request, CancellationToken cancellationToken)
    {
        var invoice = await _invoiceRepository.GetBySessionIdAsync(request.SessionId, cancellationToken);
        if (invoice == null)
        {
            _logger.LogWarning("Invoice for SessionId {SessionId} not found.", request.SessionId);
            throw new PaymentDomainException(PaymentDomainException.InvoiceNotFound, "No invoice was found for the requested parking session.");
        }

        var order = await _orderRepository.GetByIdAsync(invoice.PaymentOrderId, cancellationToken);

        InvoiceAuthorizationValidator.ValidateAccess(invoice, order, _currentActor);

        return await InvoiceCustomerDisplayResolver.MapWithDisplayNameAsync(invoice, order, _userIdentityPort, cancellationToken);
    }
}
