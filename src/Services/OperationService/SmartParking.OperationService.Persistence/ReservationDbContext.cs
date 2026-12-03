using Microsoft.EntityFrameworkCore;
using MassTransit;
using SmartParking.OperationService.Domain.Reservations;
using SmartParking.OperationService.Domain.Entities;
using SmartParking.OperationService.Domain.Incidents;
using SmartParking.OperationService.Domain.PassPlans;
using SmartParking.OperationService.Persistence.Entities;

namespace SmartParking.OperationService.Persistence;

public sealed class ReservationDbContext(DbContextOptions<ReservationDbContext> options) : DbContext(options)
{
    public DbSet<ReservationRow> Reservations => Set<ReservationRow>();
    public DbSet<ParkingSessionRow> ParkingSessions => Set<ParkingSessionRow>();
    public DbSet<SlotAllocationRow> SlotAllocations => Set<SlotAllocationRow>();
    public DbSet<SiteCapacityPoolRow> SiteCapacityPools => Set<SiteCapacityPoolRow>();
    public DbSet<StructureEditHoldRow> StructureEditHolds => Set<StructureEditHoldRow>();
    public DbSet<StructureSiteStateRow> StructureSiteStates => Set<StructureSiteStateRow>();
    public DbSet<StructureReleaseReceiptRow> StructureReleaseReceipts => Set<StructureReleaseReceiptRow>();
    public DbSet<ReservationRequest> ReservationRequests => Set<ReservationRequest>();
    public DbSet<ReservationCancellationRequest> ReservationCancellationRequests => Set<ReservationCancellationRequest>();
    public DbSet<OperationalPolicyDraftRow> OperationalPolicyDrafts => Set<OperationalPolicyDraftRow>();
    public DbSet<OutboxEventRow> OutboxEvents => Set<OutboxEventRow>();
    public DbSet<ParkingPassPlanRow> ParkingPassPlans => Set<ParkingPassPlanRow>();
    public DbSet<ParkingPassPlanRevisionRow> ParkingPassPlanRevisions => Set<ParkingPassPlanRevisionRow>();
    public DbSet<SubscribedVehicleRow> SubscribedVehicles => Set<SubscribedVehicleRow>();
    public DbSet<PassSubscriptionRequest> PassSubscriptionRequests => Set<PassSubscriptionRequest>();
    public DbSet<SearchFacilityProjectionRow> SearchFacilityProjections => Set<SearchFacilityProjectionRow>();
    public DbSet<SessionFine> SessionFines => Set<SessionFine>();
    public DbSet<SessionCheckoutPreparation> SessionCheckoutPreparations => Set<SessionCheckoutPreparation>();
    public DbSet<FinancialAppeal> FinancialAppeals => Set<FinancialAppeal>();
    public DbSet<FinancialAppealHistory> FinancialAppealHistory => Set<FinancialAppealHistory>();
    public DbSet<OperationalIncident> OperationalIncidents => Set<OperationalIncident>();
    public DbSet<OperationalIncidentHistoryEntry> OperationalIncidentHistory => Set<OperationalIncidentHistoryEntry>();
    public DbSet<ViolationFinding> ViolationFindings => Set<ViolationFinding>();
    public DbSet<SlotOverrideAudit> SlotOverrideAudits => Set<SlotOverrideAudit>();
    public DbSet<ConflictRecoveryRecord> ConflictRecoveryRecords => Set<ConflictRecoveryRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.AddTransactionalOutboxEntities();
        modelBuilder.Entity<ReservationAdmissionState>().HasKey(x => x.CorrelationId);
        Map<ReservationAdmissionState>(modelBuilder, "reservation_admission_sagas");
        Map<ReservationRequest>(modelBuilder, "reservation_requests");
        modelBuilder.Entity<ReservationRow>().Property(x => x.AcceptedPricingSnapshot).HasColumnType("jsonb");
        Map<OperationalPolicyRow>(modelBuilder, "operational_policies");
        modelBuilder.Entity<OperationalPolicyRow>().Property(x => x.OverrideBounds).HasColumnType("jsonb");
        modelBuilder.Entity<OperationalPolicyRow>().Property(x => x.ParkingProductEnabled).HasColumnType("jsonb");
        Map<OperationalPolicyDraftRow>(modelBuilder, "operational_policy_drafts");
        modelBuilder.Entity<OperationalPolicyDraftRow>().Property(x => x.DraftPayload).HasColumnType("jsonb");
        modelBuilder.Entity<OperationalPolicyDraftRow>().HasIndex(x => x.SiteId).IsUnique();
        Map<ReservationQuotaConfig>(modelBuilder, "reservation_quota_configs");
        modelBuilder.Entity<ReservationQuotaConfig>().HasIndex(x => new { x.TenantId, x.SiteId, x.VehicleType })
            .IsUnique().HasDatabaseName("uq_reservation_quota_scope");
        Map<ReservationCancellationEvidence>(modelBuilder, "reservation_cancellation_evidence");
        modelBuilder.Entity<ReservationCancellationEvidence>().Property(x => x.PolicySnapshot).HasColumnType("jsonb");
        modelBuilder.Entity<ReservationCancellationEvidence>().HasIndex(x => x.ReservationId).IsUnique();
        modelBuilder.Entity<OperationalPolicyRow>().Property(x => x.OverrideBounds).HasColumnType("jsonb");
        modelBuilder.Entity<ReservationRow>().Property(x => x.AcceptedOperationalPolicySnapshot).HasColumnType("jsonb");
        modelBuilder.Entity<ReservationRequest>().Property(x => x.IntentJson).HasColumnType("jsonb");
        modelBuilder.Entity<ReservationRequest>().HasIndex(x => new { x.AccountId, x.Operation, x.IdempotencyKey }).IsUnique();
        modelBuilder.Entity<ReservationCancellationState>().HasKey(x => x.CorrelationId);
        Map<ReservationCancellationState>(modelBuilder, "reservation_cancellation_sagas");
        Map<ReservationCancellationRequest>(modelBuilder, "reservation_cancellation_requests");
        modelBuilder.Entity<ReservationCancellationRequest>()
            .HasIndex(x => new { x.AccountId, x.ReservationId, x.IdempotencyKey })
            .IsUnique();
        Map<ReservationRow>(modelBuilder, "reservations");
        modelBuilder.Entity<ReservationRow>().HasIndex(x => x.QuoteId).IsUnique();
        modelBuilder.Entity<ReservationRow>().Property(x => x.Version).IsConcurrencyToken();
        Map<ParkingSessionRow>(modelBuilder, "parking_sessions");
        modelBuilder.Entity<ParkingSessionRow>().Property(x => x.Version).IsConcurrencyToken();
        Map<SubscribedVehicleRow>(modelBuilder, "subscribed_vehicles");
        modelBuilder.Entity<SubscribedVehicleRow>().HasKey(x => x.SubscriptionId);
        Map<SlotAllocationRow>(modelBuilder, "slot_allocations");
        Map<SiteCapacityPoolRow>(modelBuilder, "site_capacity_pools");
        Map<StructureEditHoldRow>(modelBuilder, "structure_edit_holds");
        Map<StructureSiteStateRow>(modelBuilder, "structure_site_state");
        Map<StructureReleaseReceiptRow>(modelBuilder, "structure_release_receipts");
        Map<OutboxEventRow>(modelBuilder, "outbox_events");
        modelBuilder.Entity<StructureEditHoldRow>().HasKey(x => x.SiteId);
        modelBuilder.Entity<StructureEditHoldRow>().HasIndex(x => x.Token).IsUnique();
        modelBuilder.Entity<StructureSiteStateRow>().HasKey(x => x.SiteId);
        modelBuilder.Entity<StructureReleaseReceiptRow>().HasKey(x => x.Token);
        modelBuilder.Entity<StructureReleaseReceiptRow>().Property(x => x.Outcome).HasColumnType("jsonb");
        modelBuilder.Entity<OutboxEventRow>().HasKey(x => x.EventId);
        modelBuilder.Entity<OutboxEventRow>().Property(x => x.EventType).HasMaxLength(64);
        modelBuilder.Entity<OutboxEventRow>().Property(x => x.Payload).HasColumnType("jsonb");
        modelBuilder.Entity<OutboxEventRow>().HasIndex(x => x.SequenceNumber);
        modelBuilder.Entity<OutboxEventRow>().HasIndex(x => new { x.SiteId, x.SequenceNumber });

        Map<ParkingPassPlanRow>(modelBuilder, "parking_pass_plans");
        modelBuilder.Entity<ParkingPassPlanRow>().Property(x => x.DraftPayload).HasColumnType("jsonb");
        modelBuilder.Entity<ParkingPassPlanRow>().HasIndex(x => new { x.SiteId, x.ProductType }).IsUnique();

        Map<ParkingPassPlanRevisionRow>(modelBuilder, "parking_pass_plan_revisions");
        modelBuilder.Entity<ParkingPassPlanRevisionRow>().Property(x => x.VehicleTypes).HasColumnType("jsonb");
        modelBuilder.Entity<ParkingPassPlanRevisionRow>().Property(x => x.OrdinaryCoverageRules).HasColumnType("jsonb");
        modelBuilder.Entity<ParkingPassPlanRevisionRow>().HasIndex(x => new { x.PlanId, x.RevisionNumber }).IsUnique();
        modelBuilder.Entity<ParkingPassPlanRevisionRow>().HasIndex(x => new { x.PlanId, x.IdempotencyKey }).IsUnique()
            .HasFilter("idempotency_key IS NOT NULL");

        Map<SubscribedVehicleRow>(modelBuilder, "subscribed_vehicles");
        modelBuilder.Entity<SubscribedVehicleRow>().HasKey(x => x.SubscriptionId);
        modelBuilder.Entity<SubscribedVehicleRow>().Property(x => x.LicensePlate).HasMaxLength(50).IsRequired();
        modelBuilder.Entity<SubscribedVehicleRow>().Property(x => x.VehicleType).HasMaxLength(50).IsRequired();
        modelBuilder.Entity<SubscribedVehicleRow>().HasIndex(x => x.TransactionId).IsUnique();
        modelBuilder.Entity<SubscribedVehicleRow>().ToTable(table =>
        {
            table.HasCheckConstraint("ck_subscribed_vehicles_vehicle_type", "vehicle_type IN ('CAR', 'MOTORCYCLE', 'OVERSIZED')");
            table.HasCheckConstraint("ck_subscribed_vehicles_period", "expire_at > active_at");
        });

        Map<PassSubscriptionRequest>(modelBuilder, "pass_subscription_requests");
        modelBuilder.Entity<PassSubscriptionRequest>().HasIndex(x => new { x.AccountId, x.IdempotencyKey }).IsUnique();
        modelBuilder.Entity<PassSubscriptionRequest>().HasIndex(x => new { x.State, x.NextActionAt });
        modelBuilder.Entity<PassSubscriptionRequest>().Property(x => x.PlanSnapshotJson).HasColumnType("jsonb");
        modelBuilder.Entity<PassSubscriptionRequest>().Property(x => x.FinancialSnapshotJson).HasColumnType("jsonb");

        Map<SearchFacilityProjectionRow>(modelBuilder, "search_facility_projections");
        modelBuilder.Entity<SearchFacilityProjectionRow>().HasKey(x => x.SiteId);

        Map<SessionFine>(modelBuilder, "session_fines");
        modelBuilder.Entity<SessionFine>().Property(x => x.Version).IsConcurrencyToken();

        Map<SessionCheckoutPreparation>(modelBuilder, "session_checkout_preparations");
        modelBuilder.Entity<SessionCheckoutPreparation>().Property(x => x.FrozenFineSnapshot).HasColumnType("jsonb");

        Map<FinancialAppeal>(modelBuilder, "financial_appeals");
        modelBuilder.Entity<FinancialAppeal>().Property(x => x.Version).IsConcurrencyToken();
        modelBuilder.Entity<FinancialAppeal>().HasIndex(x => x.AppealNumber).IsUnique();
        modelBuilder.Entity<FinancialAppeal>().HasIndex(x => new { x.DriverAccountId, x.TargetType, x.TargetId }).IsUnique();
        modelBuilder.Entity<FinancialAppeal>().HasIndex(x => new { x.DriverAccountId, x.IdempotencyKey }).IsUnique()
            .HasFilter("idempotency_key IS NOT NULL");

        Map<FinancialAppealHistory>(modelBuilder, "financial_appeal_history");

        Map<OperationalIncident>(modelBuilder, "operational_incidents");
        modelBuilder.Entity<OperationalIncident>().Property(x => x.Id).ValueGeneratedNever();
        modelBuilder.Entity<OperationalIncident>().Property(x => x.Version).IsConcurrencyToken();
        modelBuilder.Entity<OperationalIncident>().HasIndex(x => new { x.SiteId, x.IdempotencyKey }).IsUnique()
            .HasFilter("idempotency_key IS NOT NULL");

        Map<OperationalIncidentHistoryEntry>(modelBuilder, "operational_incident_history");
        modelBuilder.Entity<OperationalIncidentHistoryEntry>().Property(x => x.Id).ValueGeneratedNever();
        modelBuilder.Entity<OperationalIncidentHistoryEntry>()
            .HasOne<OperationalIncident>()
            .WithMany()
            .HasForeignKey(x => x.IncidentId);

        Map<ViolationFinding>(modelBuilder, "violation_findings");
        modelBuilder.Entity<ViolationFinding>().Property(x => x.Id).ValueGeneratedNever();
        modelBuilder.Entity<ViolationFinding>().Property(x => x.AllocationHistorySnapshot).HasColumnType("jsonb");
        modelBuilder.Entity<ViolationFinding>().Property(x => x.Version).IsConcurrencyToken();
        modelBuilder.Entity<ViolationFinding>().HasIndex(x => new { x.SiteId, x.IdempotencyKey }).IsUnique()
            .HasFilter("idempotency_key IS NOT NULL");
        modelBuilder.Entity<ViolationFinding>()
            .HasOne<OperationalIncident>()
            .WithMany()
            .HasForeignKey(x => x.IncidentId);

        Map<SlotOverrideAudit>(modelBuilder, "slot_override_audits");
        modelBuilder.Entity<SlotOverrideAudit>().Property(x => x.Id).ValueGeneratedNever();
        modelBuilder.Entity<SlotOverrideAudit>().HasIndex(x => new { x.SiteId, x.IdempotencyKey }).IsUnique()
            .HasFilter("idempotency_key IS NOT NULL");
        modelBuilder.Entity<SlotOverrideAudit>()
            .HasOne<OperationalIncident>()
            .WithMany()
            .HasForeignKey(x => x.IncidentId);

        Map<ConflictRecoveryRecord>(modelBuilder, "conflict_recovery_records");
        modelBuilder.Entity<ConflictRecoveryRecord>().Property(x => x.Id).ValueGeneratedNever();
        modelBuilder.Entity<ConflictRecoveryRecord>().HasIndex(x => new { x.SiteId, x.IdempotencyKey }).IsUnique()
            .HasFilter("idempotency_key IS NOT NULL");
        modelBuilder.Entity<ConflictRecoveryRecord>()
            .HasOne<OperationalIncident>()
            .WithMany()
            .HasForeignKey(x => x.IncidentId);
        modelBuilder.Entity<ConflictRecoveryRecord>()
            .HasOne<SlotAllocationRow>()
            .WithMany()
            .HasForeignKey(x => x.ResultingAllocationId);
        modelBuilder.Entity<ConflictRecoveryRecord>()
            .HasOne<ReservationRow>()
            .WithMany()
            .HasForeignKey(x => x.ReservationId);
    }

    private static void Map<TEntity>(ModelBuilder modelBuilder, string table) where TEntity : class
    {
        var entity = modelBuilder.Entity<TEntity>();
        entity.ToTable(table);
        foreach (var property in entity.Metadata.GetProperties())
            property.SetColumnName(ToSnakeCase(property.Name));
    }

    private static string ToSnakeCase(string value)
    {
        var result = new System.Text.StringBuilder(value.Length + 8);
        for (var i = 0; i < value.Length; i++)
        {
            if (char.IsUpper(value[i]) && i > 0)
                result.Append('_');
            result.Append(char.ToLowerInvariant(value[i]));
        }
        return result.ToString();
    }
}
