using SmartParking.UserService.Domain.Entities;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Usecase.Vehicles;

namespace SmartParking.UserService.Tests;

public sealed class VehicleRegistrationEvidenceTests
{
    private static readonly Guid AccountA = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid AccountB = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly DateTimeOffset From = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset AsOf = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ActiveAndClosedPeriodsRemainSeparated()
    {
        var active = CreatePeriod(AccountA, "51A12345", "CAR", From.AddDays(1), null);
        var closed = CreatePeriod(AccountA, "51A12345", "CAR", From.AddDays(10), From.AddDays(20));
        var result = Evaluate([active, closed]);

        Assert.Equal("INVALID", result.Status);
        Assert.False(result.Complete);
        Assert.Equal("OVERLAPPING_SAME_ACCOUNT_PERIODS", result.Reason);
    }

    [Fact]
    public void RepeatedNonOverlappingPeriodsRemainComplete()
    {
        var first = CreatePeriod(AccountA, "51A12345", "CAR", From.AddDays(1), From.AddDays(10));
        var second = CreatePeriod(AccountA, "51A12345", "CAR", From.AddDays(20), null);
        var result = Evaluate([first, second]);

        Assert.Equal("COMPLETE", result.Status);
        Assert.True(result.Complete);
        Assert.Equal(2, result.Periods.Count);
    }

    [Fact]
    public void CrossAccountOverlapFailsClosedWithoutForeignDetails()
    {
        var first = CreatePeriod(AccountA, "51A12345", "CAR", From, From.AddDays(20));
        var second = CreatePeriod(AccountB, "51A12345", "CAR", From.AddDays(10), From.AddDays(30));
        var result = Evaluate([first], [first, second]);

        Assert.Equal("INVALID", result.Status);
        Assert.Equal("CROSS_ACCOUNT_CONTRADICTORY_PERIODS", result.Reason);
        Assert.Empty(result.Periods);
    }

    [Fact]
    public void InvalidPositiveDurationFailsClosed()
    {
        var invalid = CreatePeriod(AccountA, "51A12345", "CAR", From.AddDays(10), From.AddDays(10));
        var result = Evaluate([invalid]);

        Assert.Equal("INVALID", result.Status);
        Assert.Equal("RELEVANT_INVALID_PERIOD", result.Reason);
    }

    [Fact]
    public void UnsupportedCategoryIsNotPublished()
    {
        var invalid = CreatePeriod(AccountA, "51A12345", "BICYCLE", From.AddDays(1), null);
        var result = Evaluate([invalid]);

        Assert.Equal("INVALID", result.Status);
        Assert.Equal("RELEVANT_INVALID_PERIOD", result.Reason);
    }

    [Fact]
    public void NullAttributedRelevantPeriodFailsClosed()
    {
        var nullAttributed = CreatePeriod(Guid.Empty, "51A12345", "CAR", From.AddDays(5), null);
        nullAttributed.AccountId = null;
        var result = Evaluate([], [nullAttributed]);

        Assert.Equal("INVALID", result.Status);
        Assert.Equal("NULL_ATTRIBUTION_CONFLICT", result.Reason);
        Assert.Empty(result.Periods);
    }

    [Fact]
    public void LimitPlusOneIsTruncated()
    {
        var periods = Enumerable.Range(1, 101)
            .Select(index => CreatePeriod(AccountA, $"51A{10000 + index:D5}", "CAR", From.AddHours(index), null))
            .ToArray();

        var result = VehicleRegistrationEvidenceEvaluator.Evaluate(
            AccountA,
            From,
            To,
            100,
            AsOf,
            periods,
            periods,
            false,
            provenanceEstablished: true);

        Assert.Equal("TRUNCATED", result.Status);
        Assert.False(result.Complete);
        Assert.Empty(result.Periods);
    }

    [Fact]
    public void EmptyEvidenceIsCompleteAndNoEvidenceIsFabricated()
    {
        var result = Evaluate([]);

        Assert.Equal("COMPLETE", result.Status);
        Assert.True(result.Complete);
        Assert.Empty(result.Periods);
        Assert.Null(result.Reason);
    }

    [Fact]
    public async Task ValidatorAcceptsOnlyNonemptyAccountValidRangeAndBoundedLimit()
    {
        var validator = new GetVehicleRegistrationEvidenceQueryValidator();

        var emptyAccount = await validator.ValidateAsync(
            new GetVehicleRegistrationEvidenceQuery(Guid.Empty, From, To, 100));
        Assert.False(emptyAccount.IsValid);

        var invalidRange = await validator.ValidateAsync(
            new GetVehicleRegistrationEvidenceQuery(AccountA, To, From, 100));
        Assert.False(invalidRange.IsValid);

        var excessiveLimit = await validator.ValidateAsync(
            new GetVehicleRegistrationEvidenceQuery(AccountA, From, To, 101));
        Assert.False(excessiveLimit.IsValid);

        var valid = await validator.ValidateAsync(
            new GetVehicleRegistrationEvidenceQuery(AccountA, From, To, 100));
        Assert.True(valid.IsValid);
    }

    [Fact]
    public void EvaluationContextIsExplicitlyNotCommitWatermarked()
    {
        var result = Evaluate([]);

        Assert.Equal("CONTROLLED_USER_DB_READS", result.EvaluationContext.SnapshotKind);
        Assert.Equal("NOT_SINGLE_SNAPSHOT_OR_COMMIT_WATERMARKED", result.EvaluationContext.TemporalGuarantee);
    }

    [Fact]
    public async Task HandlerPassesBoundedScopeAndControlledAsOfToRepository()
    {
        var repository = new RecordingVehicleRepository();
        var clock = new FixedClock(AsOf);
        var handler = new GetVehicleRegistrationEvidenceQueryHandler(repository, clock);

        var result = await handler.Handle(
            new GetVehicleRegistrationEvidenceQuery(AccountA, From, To, 17),
            CancellationToken.None);

        Assert.Same(repository.Result, result);
        Assert.Equal(AccountA, repository.AccountId);
        Assert.Equal(From, repository.FromUtc);
        Assert.Equal(To, repository.ToUtc);
        Assert.Equal(17, repository.Limit);
        Assert.Equal(AsOf, repository.AsOfUtc);
    }

    private static RegisteredVehicle CreatePeriod(
        Guid accountId,
        string plate,
        string vehicleType,
        DateTimeOffset registeredAt,
        DateTimeOffset? removedAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            CanonicalPlate = plate,
            VehicleType = vehicleType,
            CreatedAt = registeredAt,
            DeletedAt = removedAt
        };

    private static VehicleRegistrationEvidenceResult Evaluate(
        IReadOnlyList<RegisteredVehicle> owned,
        IReadOnlyList<RegisteredVehicle>? integrity = null) =>
        VehicleRegistrationEvidenceEvaluator.Evaluate(
            AccountA,
            From,
            To,
            100,
            AsOf,
            owned,
            integrity ?? owned,
            false,
            provenanceEstablished: true);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class RecordingVehicleRepository : IVehicleRepository
    {
        public Guid AccountId { get; private set; }
        public DateTimeOffset FromUtc { get; private set; }
        public DateTimeOffset ToUtc { get; private set; }
        public int Limit { get; private set; }
        public DateTimeOffset AsOfUtc { get; private set; }
        public VehicleRegistrationEvidenceResult Result { get; } =
            new(
                AccountA,
                "COMPLETE",
                true,
                null,
                new VehicleRegistrationEvidenceEvaluationContext(
                    AsOf,
                    "CONTROLLED_USER_DB_READS",
                    "NOT_SINGLE_SNAPSHOT_OR_COMMIT_WATERMARKED"),
                []);

        public Task<VehicleRegistrationEvidenceResult> ReadRegistrationEvidenceAsync(
            Guid accountId,
            DateTimeOffset fromUtc,
            DateTimeOffset toUtc,
            int limit,
            DateTimeOffset asOfUtc,
            CancellationToken ct)
        {
            AccountId = accountId;
            FromUtc = fromUtc;
            ToUtc = toUtc;
            Limit = limit;
            AsOfUtc = asOfUtc;
            return Task.FromResult(Result);
        }

        public Task<IReadOnlyList<RegisteredVehicle>> ListAsync(Guid accountId, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<RegisteredVehicle?> FindForUpdateAsync(Guid id, Guid accountId, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<RegisteredVehicle?> FindOwnedAsync(Guid id, Guid accountId, bool forUpdate, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task LockPlateAsync(string plate, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<RegisteredVehicle?> FindActiveAsync(string plate, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<bool> HasHistoryAsync(string plate, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<bool> TryAddAsync(RegisteredVehicle vehicle, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<VehicleBinding?> ResolveBindingAsync(Guid accountId, Guid vehicleId, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
