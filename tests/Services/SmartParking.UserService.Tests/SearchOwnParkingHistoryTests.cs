using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using SmartParking.UserService.Domain.Entities;
using UserService.Application.Authorization;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.Common.Models.Exceptions;
using UserService.Application.Usecase.Vehicles;
using UserService.Infrastructure.Services;

namespace SmartParking.UserService.Tests;

public sealed class SearchOwnParkingHistoryTests
{
    private static readonly DateTimeOffset RegisteredAt =
        new(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private static readonly Guid AccountId =
        Guid.Parse("10000000-0000-0000-0000-000000000001");

    [Fact]
    public async Task ForeignVehicleIdIsRejectedBeforeOperationsCall()
    {
        var fixture = CreateHandler([]);
        var selectedId = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<AuthException>(() => fixture.Handler.Handle(
            new SearchOwnParkingHistoryQuery(new([selectedId], "ALL")),
            CancellationToken.None));

        Assert.Equal("VEHICLE_SELECTION", error.Code);
        Assert.Equal(404, error.StatusCode);
        Assert.Equal(0, fixture.Operations.CallCount);
        Assert.Equal(new[] { selectedId }, fixture.Vehicles.SelectedVehicleIds);
    }

    [Fact]
    public async Task ContradictoryCrossAccountPeriodFailsClosedWithoutOperationsCall()
    {
        var fixture = CreateHandler(
        [
            new VehicleRegistrationPeriodEvidence(
                Guid.NewGuid(), "51A12345", "CAR", RegisteredAt, null,
                HasContradictoryOwnership: true)
        ]);

        var error = await Assert.ThrowsAsync<AuthException>(() => fixture.Handler.Handle(
            new SearchOwnParkingHistoryQuery(new(null, "ALL")),
            CancellationToken.None));

        Assert.Equal("VEHICLE_HISTORY_AMBIGUOUS", error.Code);
        Assert.Equal(409, error.StatusCode);
        Assert.DoesNotContain(AccountId.ToString(), error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, fixture.Operations.CallCount);
    }

    [Fact]
    public async Task SendsAuthoritativeRegistrationFactsInOneOperationsRequest()
    {
        var vehicleId = Guid.NewGuid();
        var removedAt = RegisteredAt.AddYears(1);
        var period = new VehicleRegistrationPeriodEvidence(
            vehicleId, "51A12345", "CAR", RegisteredAt, removedAt,
            HasContradictoryOwnership: false);
        var fixture = CreateHandler([period]);

        await fixture.Handler.Handle(
            new SearchOwnParkingHistoryQuery(new([vehicleId], "ALL")),
            CancellationToken.None);

        var sent = Assert.IsType<OperationsParkingHistoryRequest>(fixture.Operations.Request);
        Assert.Equal(1, fixture.Operations.CallCount);
        Assert.Equal(AccountId, sent.AccountId);
        var sentPeriod = Assert.Single(sent.Vehicles);
        Assert.Equal(vehicleId, sentPeriod.VehicleId);
        Assert.Equal("51A12345", sentPeriod.CanonicalPlate);
        Assert.Equal("CAR", sentPeriod.VehicleType);
        Assert.Equal(RegisteredAt, sentPeriod.RegisteredAt);
        Assert.Equal(removedAt, sentPeriod.RemovedAt);
    }

    [Fact]
    public async Task AppliesNormalPaginationAfterOperationsMatching()
    {
        var sessions = new[]
        {
            Session("50000000-0000-0000-0000-000000000001", RegisteredAt.AddHours(3)),
            Session("50000000-0000-0000-0000-000000000002", RegisteredAt.AddHours(2)),
            Session("50000000-0000-0000-0000-000000000003", RegisteredAt.AddHours(1))
        };
        var fixture = CreateHandler([], sessions);

        var page = await fixture.Handler.Handle(
            new SearchOwnParkingHistoryQuery(new([], "ALL", Page: 2, PageSize: 2)),
            CancellationToken.None);

        var item = Assert.Single(page.Items);
        Assert.Equal(sessions[2].ParkingSessionId, item.Id);
        Assert.Equal(3, page.TotalCount);
        Assert.Equal(2, page.Page);
        Assert.Equal(2, page.PageSize);
        Assert.False(page.HasMore);
    }

    [Fact]
    public async Task OversizedPageOffsetReturnsEmptyPageWithoutOverflow()
    {
        var fixture = CreateHandler([], [Session(
            "50000000-0000-0000-0000-000000000004", RegisteredAt)]);

        var page = await fixture.Handler.Handle(
            new SearchOwnParkingHistoryQuery(new([], "ALL", Page: int.MaxValue, PageSize: 100)),
            CancellationToken.None);

        Assert.Empty(page.Items);
        Assert.Equal(1, page.TotalCount);
        Assert.Equal(int.MaxValue, page.Page);
        Assert.False(page.HasMore);
    }

    [Fact]
    public async Task OperationsDependencyFailureIsNotReturnedAsEmptyHistory()
    {
        using var rsa = RSA.Create(2048);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ParkingHistoryIntegration:Enabled"] = "true",
                ["ParkingHistoryIntegration:UserServicePrivateKeyPem"] = rsa.ExportRSAPrivateKeyPem()
            })
            .Build();
        using var client = new HttpClient(new FixedResponseHandler(
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)))
        {
            BaseAddress = new Uri("http://operation-service.test/")
        };
        var operations = new OperationsParkingHistoryClient(client, configuration);

        var error = await Assert.ThrowsAsync<AuthException>(() => operations.ReadAsync(
            new OperationsParkingHistoryRequest(AccountId, "ALL", []),
            CancellationToken.None));

        Assert.Equal("PARKING_HISTORY_DEPENDENCY_FAILED", error.Code);
        Assert.Equal(503, error.StatusCode);
    }

    private static HistoryFixture CreateHandler(
        IReadOnlyList<VehicleRegistrationPeriodEvidence> periods,
        IReadOnlyList<OperationsParkingSession>? sessions = null)
    {
        var userId = Guid.NewGuid();
        var current = new CurrentAccessContext(
            new User { Id = userId },
            new Account { Id = AccountId, UserId = userId, RoleCode = "DRIVER" },
            new AuthSession
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                AccountId = AccountId,
                AccessTokenId = Guid.NewGuid()
            },
            "DRIVER",
            "driver");

        var authorization = DispatchProxy.Create<
            IAccountAuthorizationService, HistoryAuthorizationProxy>();
        ((HistoryAuthorizationProxy)(object)authorization).Current = current;

        var vehicleRepository = DispatchProxy.Create<
            IVehicleRepository, HistoryVehicleRepositoryProxy>();
        var vehicleProxy = (HistoryVehicleRepositoryProxy)(object)vehicleRepository;
        vehicleProxy.Periods = periods;

        var operations = new RecordingOperationsClient(sessions ?? []);
        var handler = new SearchOwnParkingHistoryQueryHandler(
            new TestCurrentActor(userId, "driver", AccountId),
            authorization,
            vehicleRepository,
            operations);
        return new(handler, vehicleProxy, operations);
    }

    private static OperationsParkingSession Session(string id, DateTimeOffset entryTime) =>
        new(Guid.Parse(id), Guid.NewGuid(), "51A12345", "CAR", "WALK_IN",
            null, entryTime, null, "COMPLETED");

    private sealed record HistoryFixture(
        SearchOwnParkingHistoryQueryHandler Handler,
        HistoryVehicleRepositoryProxy Vehicles,
        RecordingOperationsClient Operations);

    private sealed class RecordingOperationsClient(
        IReadOnlyList<OperationsParkingSession> sessions) : IOperationsParkingHistoryClient
    {
        public int CallCount { get; private set; }
        public OperationsParkingHistoryRequest? Request { get; private set; }

        public Task<IReadOnlyList<OperationsParkingSession>> ReadAsync(
            OperationsParkingHistoryRequest request,
            CancellationToken ct)
        {
            CallCount++;
            Request = request;
            return Task.FromResult(sessions);
        }
    }

    public class HistoryAuthorizationProxy : DispatchProxy
    {
        public CurrentAccessContext Current { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == nameof(IAccountAuthorizationService.RequireDriverAsync)
                ? Task.FromResult(Current)
                : throw new NotSupportedException($"Unexpected authorization call: {targetMethod?.Name}");
    }

    public class HistoryVehicleRepositoryProxy : DispatchProxy
    {
        public IReadOnlyList<VehicleRegistrationPeriodEvidence> Periods { get; set; } = [];
        public IReadOnlyList<Guid>? SelectedVehicleIds { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name != nameof(IVehicleRepository.ReadParkingHistoryPeriodsAsync))
                throw new NotSupportedException($"Unexpected vehicle repository call: {targetMethod?.Name}");

            SelectedVehicleIds = (IReadOnlyList<Guid>?)args?[1];
            return Task.FromResult(Periods);
        }
    }

    private sealed class FixedResponseHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(response);
    }
}
