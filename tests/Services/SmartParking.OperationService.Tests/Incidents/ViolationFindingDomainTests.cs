using SmartParking.OperationService.Domain.Incidents;

namespace SmartParking.OperationService.Tests.Incidents;

public sealed class ViolationFindingDomainTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid SiteId = Guid.NewGuid();
    private static readonly Guid ActorId = Guid.NewGuid();
    private static readonly Guid SlotA = Guid.NewGuid();
    private static readonly Guid SlotB = Guid.NewGuid();

    [Fact]
    public void ReportSuspectedRejectsReallocationFalsePositive()
    {
        var now = DateTimeOffset.UtcNow;
        var ex = Assert.Throws<IncidentDomainException>(() =>
            ViolationFinding.ReportSuspected(
                TenantId, SiteId, ActorId,
                incidentId: null, sessionId: Guid.NewGuid(), reservationId: Guid.NewGuid(),
                observedSlotId: SlotB, expectedSlotId: SlotA, actualAllocationId: Guid.NewGuid(),
                observedSlotMatchesAcceptedReallocation: true,
                violationCategory: ViolationCategory.WrongSlotParking,
                observationTime: now, receiptTime: now,
                evidenceAvailable: true, lprConfidence: 0.95m,
                notes: "Parked in reallocated bay B.",
                allocationHistorySnapshotJson: "[]", idempotencyKey: null));

        Assert.Equal(422, ex.StatusCode);
        Assert.Equal("REALLOCATION_NOT_VIOLATION", ex.Code);
    }

    [Fact]
    public void ConfirmRequiresEvidenceEvenWithHighLprConfidenceAndRejectsUnpermittedConsequence()
    {
        var now = DateTimeOffset.UtcNow;
        var finding = ViolationFinding.ReportSuspected(
            TenantId, SiteId, ActorId,
            incidentId: null, sessionId: Guid.NewGuid(), reservationId: null,
            observedSlotId: SlotB, expectedSlotId: SlotA, actualAllocationId: null,
            observedSlotMatchesAcceptedReallocation: false,
            violationCategory: ViolationCategory.WrongSlotParking,
            observationTime: now.AddMinutes(-2), receiptTime: now,
            evidenceAvailable: false, lprConfidence: 0.99m,
            notes: "High LPR confidence only, no photo evidence attached yet.",
            allocationHistorySnapshotJson: "[]", idempotencyKey: null);

        finding.Review(ViolationStatus.InReview, ActorId, 1, "Checking gate log", null, null, null, now.AddMinutes(1));

        var noEvidenceEx = Assert.Throws<IncidentDomainException>(() =>
            finding.Review(ViolationStatus.Confirmed, ActorId, 2, "Confirming from LPR score",
                PermittedViolationConsequence.DocumentedCorrection, null, null, now.AddMinutes(2)));
        Assert.Equal(422, noEvidenceEx.StatusCode);
        Assert.Equal("EVIDENCE_REQUIRED_FOR_CONFIRMATION", noEvidenceEx.Code);

        var forbiddenConsequenceEx = Assert.Throws<IncidentDomainException>(() =>
            finding.Review(ViolationStatus.Confirmed, ActorId, 2, "Verified with photo",
                "TOW_VEHICLE", null, evidenceAvailable: true, now.AddMinutes(2)));
        Assert.Equal(400, forbiddenConsequenceEx.StatusCode);
        Assert.Equal("UNSUPPORTED_CONSEQUENCE", forbiddenConsequenceEx.Code);

        finding.Review(ViolationStatus.Confirmed, ActorId, 2, "Verified entry photo and manual inspection.",
            PermittedViolationConsequence.PublishedObligationApplied, "OBLIGATION-WRONG-SLOT-V1",
            evidenceAvailable: true, now.AddMinutes(3));

        Assert.Equal(ViolationStatus.Confirmed, finding.Status);
        Assert.Equal(PermittedViolationConsequence.PublishedObligationApplied, finding.PermittedConsequence);
        Assert.Equal("OBLIGATION-WRONG-SLOT-V1", finding.PublishedObligationRef);
    }
}
