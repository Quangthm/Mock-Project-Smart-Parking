using SmartParking.Contracts.Facility;
using SmartParking.FacilityService.Application;
using SmartParking.FacilityService.Application.Common.Interfaces.Persistence;
using SmartParking.FacilityService.Application.Usecases.Occupancy.Commands.ApplyOccupancyProjection;
using SmartParking.FacilityService.Infrastructure.Messaging;
using SmartParking.FacilityService.Persistence;
using SmartParking.FacilityService.Tests.TestDoubles;

namespace SmartParking.FacilityService.Tests;

public sealed class OccupancyProjectionDuplicateHintTests
{
    [Fact]
    public void OccupancyProjectionRepository_HasSingleParkingDbContextDependency_WithoutLayoutInvalidationPublisher()
    {
        var ctors = typeof(OccupancyProjectionRepository).GetConstructors();
        var ctor = Assert.Single(ctors);
        var parameters = ctor.GetParameters();

        var param = Assert.Single(parameters);
        Assert.Equal(typeof(ParkingDbContext), param.ParameterType);
    }

    [Fact]
    public async Task ApplyOccupancyProjectionCommandHandler_DelegatesProjectionWithoutStagingLayoutInvalidation()
    {
        var repo = new StubProjectionRepository(appliedResult: true);
        var uow = new FakeUnitOfWork();
        var handler = new ApplyOccupancyProjectionCommandHandler(repo, uow);

        var evt = new OccupancyProjectionEvent(
            Guid.NewGuid(),
            "SlotStateChanged",
            DateTimeOffset.UtcNow,
            1L,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "OCCUPIED");

        var result = await handler.Handle(new ApplyOccupancyProjectionCommand(evt), CancellationToken.None);

        Assert.True(result);
        Assert.Equal(1, repo.CallCount);
        Assert.Equal(["begin", "commit"], uow.Calls);
    }

    [Fact]
    public async Task LayoutInvalidationOptionAContract_RemainsIntact()
    {
        var endpoint = new RecordingPublishEndpoint();
        var publisher = new MassTransitLayoutInvalidationPublisher(endpoint);
        var tenantId = Guid.NewGuid();
        var siteId = Guid.NewGuid();

        await publisher.StageAsync(tenantId, siteId, [LayoutInvalidationResources.FullLayout, LayoutInvalidationResources.CapacitySummary]);

        var evt = Assert.Single(endpoint.Published);
        Assert.Equal("smartpark.facility.layout-invalidated.v1", LayoutInvalidationResources.ExchangeName);
        Assert.Equal([LayoutInvalidationResources.FullLayout, LayoutInvalidationResources.CapacitySummary], evt.AffectedResources);
    }

    private sealed class StubProjectionRepository(bool appliedResult) : IOccupancyProjectionRepository
    {
        public int CallCount { get; private set; }

        public Task<bool> ApplyAsync(OccupancyProjectionEvent projectionEvent, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(appliedResult);
        }
    }
}
