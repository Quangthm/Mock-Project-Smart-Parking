using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Tests.Incidents;

public sealed class OperationalIncidentDomainTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid SiteId = Guid.NewGuid();
    private static readonly Guid ActorId = Guid.NewGuid();

    [Fact]
    public void ReportAndTransitionFollowsStrictLifecycleAndPreservesMissingEvidenceAttribute()
    {
        var observedAt = new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);
        var receivedAt = observedAt.AddMinutes(2);

        var (incident, initialHistory) = OperationalIncident.Report(
            TenantId, SiteId, ActorId,
            IncidentType.UnknownSlotState,
            slotId: Guid.NewGuid(),
            deviceId: null,
            sessionId: null,
            reservationId: null,
            referenceId: null,
            observationTime: observedAt,
            receiptTime: receivedAt,
            evidenceAvailable: false,
            evidenceUrl: null,
            isOfflineOutageReport: false,
            assignedTo: null,
            appealId: null,
            description: "Sensor reports UNKNOWN for bay A-03.",
            idempotencyKey: "key-1");

        Assert.Equal(IncidentStatus.Reported, incident.Status);
        Assert.False(incident.EvidenceAvailable);
        Assert.Equal(observedAt, incident.ObservationTime);
        Assert.Equal(receivedAt, incident.ReceiptTime);
        Assert.Equal(1, incident.Version);
        Assert.Equal(IncidentStatus.Reported, initialHistory.ToStatus);

        var reviewEntry = incident.Transition(
            IncidentStatus.InReview, ActorId, expectedVersion: 1,
            assignedTo: null, reason: "Operator walking to bay A-03",
            evidenceAvailable: null, evidenceUrl: null, resolutionNotes: null, appealId: null,
            occurredAt: receivedAt.AddMinutes(3));

        Assert.Equal(IncidentStatus.InReview, incident.Status);
        Assert.Equal(2, incident.Version);
        Assert.Equal(IncidentStatus.Reported, reviewEntry.FromStatus);

        var resolvedEntry = incident.Transition(
            IncidentStatus.Resolved, ActorId, expectedVersion: 2,
            assignedTo: null, reason: null,
            evidenceAvailable: false, evidenceUrl: null,
            resolutionNotes: "Bay inspected manually; kept marked without camera photo.",
            appealId: null,
            occurredAt: receivedAt.AddMinutes(8));

        Assert.Equal(IncidentStatus.Resolved, incident.Status);
        Assert.False(incident.EvidenceAvailable);
        Assert.NotNull(incident.ResolvedAt);
        Assert.Equal(3, incident.Version);
        Assert.Equal("INCIDENT_RESOLVED", resolvedEntry.Action);

        var closedEntry = incident.Transition(
            IncidentStatus.Closed, ActorId, expectedVersion: 3,
            assignedTo: null, reason: "Shift supervisor signed off.",
            evidenceAvailable: null, evidenceUrl: null, resolutionNotes: null, appealId: null,
            occurredAt: receivedAt.AddMinutes(10));

        Assert.Equal(IncidentStatus.Closed, incident.Status);
        Assert.Equal(4, incident.Version);
        Assert.Equal("INCIDENT_CLOSED", closedEntry.Action);
    }

    [Fact]
    public void TransitionRejectsSkippingStatesAndVersionConflicts()
    {
        var now = DateTimeOffset.UtcNow;
        var (incident, _) = OperationalIncident.Report(
            TenantId, SiteId, ActorId,
            IncidentType.OutageReconciliation,
            null, null, null, null, null,
            now.AddMinutes(-1), now,
            evidenceAvailable: false, evidenceUrl: null, isOfflineOutageReport: true,
            assignedTo: null, appealId: null,
            description: "Network drop at east gate; local reconciliation recorded.",
            idempotencyKey: null);

        var skipEx = Assert.Throws<IncidentDomainException>(() =>
            incident.Transition(IncidentStatus.Closed, ActorId, 1, null, "Skip", null, null, null, null, now));
        Assert.Equal(409, skipEx.StatusCode);
        Assert.Equal("INVALID_INCIDENT_TRANSITION", skipEx.Code);

        var versionEx = Assert.Throws<IncidentDomainException>(() =>
            incident.Transition(IncidentStatus.InReview, ActorId, 99, null, "Stale", null, null, null, null, now));
        Assert.Equal(409, versionEx.StatusCode);
        Assert.Equal("RESOURCE_VERSION_CONFLICT", versionEx.Code);
    }
}
