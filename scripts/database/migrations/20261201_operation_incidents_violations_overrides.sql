-- Upgrade OperationService schema for SPARK-334 ([US-O05]):
-- Operational incidents lifecycle (REPORTED -> IN_REVIEW -> RESOLVED -> CLOSED),
-- immutable incident history, suspected-violation findings, audited manual slot overrides,
-- and reservation-conflict recovery records.
BEGIN;
SET LOCAL lock_timeout = '5s';
SET LOCAL statement_timeout = '30s';

ALTER TABLE public.operational_incidents
    ADD COLUMN IF NOT EXISTS slot_id UUID,
    ADD COLUMN IF NOT EXISTS device_id UUID,
    ADD COLUMN IF NOT EXISTS session_id UUID REFERENCES public.parking_sessions(id) ON DELETE SET NULL,
    ADD COLUMN IF NOT EXISTS reservation_id UUID REFERENCES public.reservations(id) ON DELETE SET NULL,
    ADD COLUMN IF NOT EXISTS evidence_available BOOLEAN NOT NULL DEFAULT FALSE,
    ADD COLUMN IF NOT EXISTS observation_time TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ADD COLUMN IF NOT EXISTS receipt_time TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ADD COLUMN IF NOT EXISTS is_offline_outage_report BOOLEAN NOT NULL DEFAULT FALSE,
    ADD COLUMN IF NOT EXISTS appeal_id UUID,
    ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(128),
    ADD COLUMN IF NOT EXISTS version INT NOT NULL DEFAULT 1;

UPDATE public.operational_incidents
SET status = CASE status
    WHEN 'OPEN' THEN 'REPORTED'
    WHEN 'IN_PROGRESS' THEN 'IN_REVIEW'
    ELSE status
END
WHERE status IN ('OPEN', 'IN_PROGRESS');

ALTER TABLE public.operational_incidents DROP CONSTRAINT IF EXISTS operational_incidents_incident_type_check;
ALTER TABLE public.operational_incidents DROP CONSTRAINT IF EXISTS operational_incidents_status_check;
ALTER TABLE public.operational_incidents DROP CONSTRAINT IF EXISTS chk_incident_resolved_state;

ALTER TABLE public.operational_incidents
    ALTER COLUMN status SET DEFAULT 'REPORTED',
    ADD CONSTRAINT operational_incidents_incident_type_check CHECK (incident_type IN (
        'WRONG_SLOT', 'LOST_TICKET', 'UNKNOWN_SLOT_STATE', 'CHECKOUT_MISMATCH',
        'RESERVATION_CONFLICT', 'OUTAGE_RECONCILIATION', 'OTHER')),
    ADD CONSTRAINT operational_incidents_status_check CHECK (status IN ('REPORTED', 'IN_REVIEW', 'RESOLVED', 'CLOSED')),
    ADD CONSTRAINT chk_incident_resolved_state CHECK (
        (status IN ('REPORTED', 'IN_REVIEW') AND resolved_at IS NULL) OR
        (status IN ('RESOLVED', 'CLOSED') AND resolved_at IS NOT NULL)
    );

CREATE INDEX IF NOT EXISTS idx_operational_incidents_site_receipt
    ON public.operational_incidents(site_id, status, receipt_time DESC);
CREATE UNIQUE INDEX IF NOT EXISTS uq_operational_incidents_idempotency
    ON public.operational_incidents(site_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

CREATE TABLE IF NOT EXISTS public.operational_incident_history (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    incident_id UUID NOT NULL REFERENCES public.operational_incidents(id) ON DELETE CASCADE,
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    from_status VARCHAR(50),
    to_status VARCHAR(50) NOT NULL CHECK (to_status IN ('REPORTED', 'IN_REVIEW', 'RESOLVED', 'CLOSED')),
    actor_user_id UUID NOT NULL,
    action VARCHAR(80) NOT NULL,
    reason TEXT,
    evidence_available BOOLEAN NOT NULL DEFAULT FALSE,
    occurred_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX IF NOT EXISTS idx_operational_incident_history_incident
    ON public.operational_incident_history(incident_id, occurred_at ASC);

CREATE TABLE IF NOT EXISTS public.violation_findings (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    incident_id UUID REFERENCES public.operational_incidents(id) ON DELETE SET NULL,
    session_id UUID REFERENCES public.parking_sessions(id) ON DELETE SET NULL,
    reservation_id UUID REFERENCES public.reservations(id) ON DELETE SET NULL,
    observed_slot_id UUID NOT NULL,
    expected_slot_id UUID,
    actual_allocation_id UUID REFERENCES public.slot_allocations(id) ON DELETE SET NULL,
    violation_category VARCHAR(60) NOT NULL CHECK (violation_category IN (
        'WRONG_SLOT_PARKING', 'IDENTITY_MISMATCH', 'OVERSTAY_OBSERVATION', 'OTHER')),
    status VARCHAR(30) NOT NULL DEFAULT 'SUSPECTED' CHECK (status IN ('SUSPECTED', 'IN_REVIEW', 'CONFIRMED', 'DISMISSED')),
    observation_time TIMESTAMPTZ NOT NULL,
    receipt_time TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    evidence_available BOOLEAN NOT NULL DEFAULT FALSE,
    lpr_confidence NUMERIC(5,4),
    notes TEXT,
    reported_by UUID NOT NULL,
    reviewed_by UUID,
    reviewed_at TIMESTAMPTZ,
    decision_reason TEXT,
    permitted_consequence VARCHAR(50) NOT NULL DEFAULT 'NONE' CHECK (permitted_consequence IN (
        'NONE', 'ASSISTANCE_PROVIDED', 'DOCUMENTED_CORRECTION', 'PUBLISHED_OBLIGATION_APPLIED')),
    published_obligation_ref VARCHAR(120),
    allocation_history_snapshot JSONB NOT NULL DEFAULT '[]'::jsonb,
    idempotency_key VARCHAR(128),
    version INT NOT NULL DEFAULT 1,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX IF NOT EXISTS idx_violation_findings_site
    ON public.violation_findings(site_id, status, receipt_time DESC);
CREATE UNIQUE INDEX IF NOT EXISTS uq_violation_findings_idempotency
    ON public.violation_findings(site_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

CREATE TABLE IF NOT EXISTS public.slot_override_audits (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    incident_id UUID REFERENCES public.operational_incidents(id) ON DELETE SET NULL,
    reservation_id UUID REFERENCES public.reservations(id) ON DELETE SET NULL,
    session_id UUID REFERENCES public.parking_sessions(id) ON DELETE SET NULL,
    slot_id UUID NOT NULL,
    previous_slot_id UUID,
    actor_user_id UUID NOT NULL,
    approved_condition VARCHAR(60) NOT NULL CHECK (approved_condition IN (
        'ALLOCATION_CONFLICT', 'UNKNOWN_SLOT_RECOVERY', 'EMERGENCY_CORRECTION', 'GATE_MISMATCH_RECOVERY')),
    reason TEXT NOT NULL,
    previous_state VARCHAR(60) NOT NULL,
    resulting_effect VARCHAR(120) NOT NULL,
    override_status VARCHAR(30) NOT NULL DEFAULT 'APPLIED',
    idempotency_key VARCHAR(128),
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX IF NOT EXISTS idx_slot_override_audits_site
    ON public.slot_override_audits(site_id, created_at DESC);
CREATE UNIQUE INDEX IF NOT EXISTS uq_slot_override_audits_idempotency
    ON public.slot_override_audits(site_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

CREATE TABLE IF NOT EXISTS public.conflict_recovery_records (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    reservation_id UUID NOT NULL REFERENCES public.reservations(id) ON DELETE CASCADE,
    incident_id UUID REFERENCES public.operational_incidents(id) ON DELETE SET NULL,
    original_slot_id UUID,
    candidate_slot_id UUID,
    recovery_action VARCHAR(50) NOT NULL CHECK (recovery_action IN (
        'ASSIGN_ALTERNATIVE', 'ESCALATE_FACILITY_FAILURE', 'RECORD_TIE_PENDING')),
    actor_user_id UUID NOT NULL,
    reason TEXT NOT NULL,
    prior_allocation_revision INT NOT NULL DEFAULT 1,
    resulting_allocation_id UUID REFERENCES public.slot_allocations(id) ON DELETE SET NULL,
    idempotency_key VARCHAR(128),
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX IF NOT EXISTS idx_conflict_recovery_records_site
    ON public.conflict_recovery_records(site_id, reservation_id, created_at DESC);
CREATE UNIQUE INDEX IF NOT EXISTS uq_conflict_recovery_records_idempotency
    ON public.conflict_recovery_records(site_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

COMMIT;
