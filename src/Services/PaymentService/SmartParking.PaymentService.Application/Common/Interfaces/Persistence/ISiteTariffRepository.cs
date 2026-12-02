using SmartParking.PaymentService.Domain.Entities;

namespace SmartParking.PaymentService.Application.Common.Interfaces.Persistence;

public interface ISiteTariffRepository
{
    Task<IPaymentDbTransaction?> BeginTransactionAsync(
        Guid siteId,
        string vehicleType,
        CancellationToken ct = default);

    Task<IReadOnlyList<Tariff>> GetActiveTariffsBySiteAsync(
        Guid siteId,
        string? vehicleType,
        CancellationToken ct = default);

    Task<Tariff?> GetActiveTariffForUpdateAsync(
        Guid siteId,
        string vehicleType,
        CancellationToken ct = default);

    Task<IReadOnlyList<PolicyRevision>> GetRevisionsByPolicyIdsAsync(
        IReadOnlyCollection<Guid> policyIds,
        CancellationToken ct = default);

    Task<IReadOnlyList<PolicyRevision>> GetRevisionsForUpdateAsync(
        Guid policyId,
        CancellationToken ct = default);

    Task AddTariffAsync(Tariff tariff, CancellationToken ct = default);

    Task AddRevisionAsync(PolicyRevision revision, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
