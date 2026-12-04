-- Customer demo readiness upgrade. Approved by user after backup on 2026-12-03.

-- Definitions copied from the current service-owned base DDL; never replay the full base.

-- No existing business rows are removed. New incident timestamps are projected from created_at.

BEGIN;

SET LOCAL search_path=public,pg_catalog; SET LOCAL lock_timeout='5s'; SET LOCAL statement_timeout='60s';

DO $guard$ BEGIN IF current_database()<>'smartpark_operations' OR current_user<>'smartpark_operations' THEN RAISE EXCEPTION 'Unexpected DB identity'; END IF; END $guard$;

ALTER TABLE public.reservations ADD COLUMN IF NOT EXISTS facility_failure_earned_at TIMESTAMPTZ;

ALTER TABLE public.reservations ADD COLUMN IF NOT EXISTS facility_failure_reason TEXT CHECK (facility_failure_reason IN ('UNFULFILLED_AT_DEADLINE', 'UNFULFILLED_AFTER_LATE_CONFIRMATION', 'UNFULFILLED_AFTER_ASSIGNMENT_LOSS'));

ALTER TABLE public.operational_incidents ADD COLUMN IF NOT EXISTS slot_id UUID;

ALTER TABLE public.operational_incidents ADD COLUMN IF NOT EXISTS device_id UUID;

ALTER TABLE public.operational_incidents ADD COLUMN IF NOT EXISTS session_id UUID REFERENCES parking_sessions(id) ON DELETE SET NULL;

ALTER TABLE public.operational_incidents ADD COLUMN IF NOT EXISTS reservation_id UUID REFERENCES reservations(id) ON DELETE SET NULL;

ALTER TABLE public.operational_incidents ADD COLUMN IF NOT EXISTS evidence_available BOOLEAN NOT NULL DEFAULT FALSE;

ALTER TABLE public.operational_incidents ADD COLUMN IF NOT EXISTS observation_time TIMESTAMPTZ;

UPDATE public.operational_incidents SET observation_time=created_at WHERE observation_time IS NULL;

ALTER TABLE public.operational_incidents ALTER COLUMN observation_time SET DEFAULT CURRENT_TIMESTAMP;

ALTER TABLE public.operational_incidents ALTER COLUMN observation_time SET NOT NULL;

ALTER TABLE public.operational_incidents ADD COLUMN IF NOT EXISTS receipt_time TIMESTAMPTZ;

UPDATE public.operational_incidents SET receipt_time=created_at WHERE receipt_time IS NULL;

ALTER TABLE public.operational_incidents ALTER COLUMN receipt_time SET DEFAULT CURRENT_TIMESTAMP;

ALTER TABLE public.operational_incidents ALTER COLUMN receipt_time SET NOT NULL;

ALTER TABLE public.operational_incidents ADD COLUMN IF NOT EXISTS is_offline_outage_report BOOLEAN NOT NULL DEFAULT FALSE;

ALTER TABLE public.operational_incidents ADD COLUMN IF NOT EXISTS appeal_id UUID;

ALTER TABLE public.operational_incidents ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(128);

ALTER TABLE public.operational_incidents ADD COLUMN IF NOT EXISTS version INT NOT NULL DEFAULT 1;

CREATE TABLE IF NOT EXISTS reservation_cancellation_requests (
    id UUID PRIMARY KEY,
    reservation_id UUID NOT NULL REFERENCES reservations(id),
    user_id UUID NOT NULL,
    account_id UUID NOT NULL,
    idempotency_key UUID NOT NULL,
    operation TEXT NOT NULL CHECK (operation = 'CANCEL_OWN_RESERVATION'),
    requested_mode TEXT NOT NULL CHECK (requested_mode IN ('VOLUNTARY', 'FACILITY_FAILURE')),
    fingerprint TEXT NOT NULL,
    state TEXT NOT NULL CHECK (state IN ('CHECKING', 'FINALIZING', 'CANCELLED', 'REJECTED', 'DENIED', 'FAILED_DEPENDENCY')),
    account_check TEXT NOT NULL CHECK (account_check IN ('PENDING', 'SUCCEEDED', 'REJECTED', 'SKIPPED', 'FAILED_DEPENDENCY')),
    outcome_code TEXT NULL,
    resolved_reason TEXT NULL CHECK (resolved_reason IN ('VOLUNTARY', 'FACILITY_FAILURE', 'ADMIN_CORRECTION')),
    refund_requested BOOLEAN NOT NULL DEFAULT FALSE,
    restricted_until TIMESTAMPTZ NULL,
    admitted_at TIMESTAMPTZ NOT NULL,
    overall_deadline TIMESTAMPTZ NOT NULL,
    attempt_id UUID NOT NULL,
    decision_id UUID NULL,
    decided_at TIMESTAMPTZ NULL,
    completed_at TIMESTAMPTZ NULL,
    progress_version BIGINT NOT NULL DEFAULT 1 CHECK (progress_version > 0),
    UNIQUE (account_id, reservation_id, idempotency_key),
    CHECK (admitted_at < overall_deadline)
);

CREATE TABLE IF NOT EXISTS reservation_cancellation_sagas (
    correlation_id UUID PRIMARY KEY REFERENCES reservation_cancellation_requests(id),
    current_state TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS pass_subscription_requests (
    id UUID PRIMARY KEY,
    user_id UUID NOT NULL,
    account_id UUID NOT NULL,
    idempotency_key UUID NOT NULL,
    fingerprint VARCHAR(128) NOT NULL,
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    vehicle_id UUID NOT NULL,
    license_plate VARCHAR(50) NOT NULL,
    vehicle_type VARCHAR(50) NOT NULL CHECK (vehicle_type IN ('CAR', 'MOTORCYCLE', 'OVERSIZED')),
    plan_id UUID NOT NULL,
    plan_revision INT NOT NULL,
    financial_term_id UUID NOT NULL,
    financial_term_revision INT NOT NULL,
    amount NUMERIC(14,2) NOT NULL CHECK (amount > 0),
    demo_purchase BOOLEAN NOT NULL DEFAULT FALSE,
    currency VARCHAR(3) NOT NULL CHECK (currency = 'VND'),
    payment_hold_minutes INT NOT NULL CHECK (payment_hold_minutes > 0),
    plan_snapshot_json JSONB NOT NULL,
    financial_snapshot_json JSONB NOT NULL,
    state VARCHAR(32) NOT NULL,
    code VARCHAR(64),
    admitted_at TIMESTAMPTZ NOT NULL,
    overall_deadline TIMESTAMPTZ NOT NULL,
    attempt_id UUID NOT NULL,
    attempt_number INT NOT NULL,
    attempt_deadline TIMESTAMPTZ NOT NULL,
    next_action_at TIMESTAMPTZ NOT NULL,
    decision_id UUID,
    decided_at TIMESTAMPTZ,
    awaiting_reply BOOLEAN NOT NULL,
    payment_order_id UUID UNIQUE,
    payment_order_expires_at TIMESTAMPTZ,
    payment_event_id UUID UNIQUE,
    payment_transaction_id UUID UNIQUE,
    active_at TIMESTAMPTZ,
    expire_at TIMESTAMPTZ,
    UNIQUE (account_id, idempotency_key)
);

CREATE TABLE IF NOT EXISTS operational_incident_history (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    incident_id UUID NOT NULL REFERENCES operational_incidents(id) ON DELETE CASCADE,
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

CREATE TABLE IF NOT EXISTS violation_findings (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    incident_id UUID REFERENCES operational_incidents(id) ON DELETE SET NULL,
    session_id UUID REFERENCES parking_sessions(id) ON DELETE SET NULL,
    reservation_id UUID REFERENCES reservations(id) ON DELETE SET NULL,
    observed_slot_id UUID NOT NULL,
    expected_slot_id UUID,
    actual_allocation_id UUID REFERENCES slot_allocations(id) ON DELETE SET NULL,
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

CREATE TABLE IF NOT EXISTS slot_override_audits (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    incident_id UUID REFERENCES operational_incidents(id) ON DELETE SET NULL,
    reservation_id UUID REFERENCES reservations(id) ON DELETE SET NULL,
    session_id UUID REFERENCES parking_sessions(id) ON DELETE SET NULL,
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

CREATE TABLE IF NOT EXISTS conflict_recovery_records (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    reservation_id UUID NOT NULL REFERENCES reservations(id) ON DELETE CASCADE,
    incident_id UUID REFERENCES operational_incidents(id) ON DELETE SET NULL,
    original_slot_id UUID,
    candidate_slot_id UUID,
    recovery_action VARCHAR(50) NOT NULL CHECK (recovery_action IN (
        'ASSIGN_ALTERNATIVE', 'ESCALATE_FACILITY_FAILURE', 'RECORD_TIE_PENDING')),
    actor_user_id UUID NOT NULL,
    reason TEXT NOT NULL,
    prior_allocation_revision INT NOT NULL DEFAULT 1,
    resulting_allocation_id UUID REFERENCES slot_allocations(id) ON DELETE SET NULL,
    idempotency_key VARCHAR(128),
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS session_fines (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    session_id UUID NOT NULL REFERENCES parking_sessions(id) ON DELETE RESTRICT,
    account_id UUID NULL,
    fine_code VARCHAR(80) NOT NULL,
    reason TEXT NOT NULL,
    original_amount DECIMAL(14,2) NOT NULL CHECK (original_amount > 0),
    adjusted_amount DECIMAL(14,2) NOT NULL CHECK (adjusted_amount >= 0 AND adjusted_amount <= original_amount),
    status VARCHAR(30) NOT NULL DEFAULT 'ISSUED'
        CHECK (status IN ('ISSUED', 'WAIVED', 'ADJUSTED', 'PAID')),
    issued_by UUID NOT NULL,
    issued_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    version INT NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS session_checkout_preparations (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    session_id UUID NOT NULL REFERENCES parking_sessions(id) ON DELETE RESTRICT,
    cutoff_at TIMESTAMPTZ NOT NULL,
    base_fee_covered BOOLEAN NOT NULL DEFAULT FALSE,
    frozen_fine_total DECIMAL(14,2) NOT NULL DEFAULT 0 CHECK (frozen_fine_total >= 0),
    frozen_fine_snapshot JSONB NOT NULL DEFAULT '[]'::jsonb,
    payment_order_id UUID NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS financial_appeals (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    appeal_number VARCHAR(100) NOT NULL UNIQUE,
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    driver_account_id UUID NOT NULL,
    target_type VARCHAR(40) NOT NULL
        CHECK (target_type IN ('PAID_PARKING_FEE', 'PAID_CHECKOUT_FINE', 'ISSUED_UNPAID_FINE')),
    target_id UUID NOT NULL,
    session_id UUID NULL REFERENCES parking_sessions(id) ON DELETE RESTRICT,
    session_fine_id UUID NULL REFERENCES session_fines(id) ON DELETE RESTRICT,
    payment_order_id UUID NULL,
    payment_collection_id UUID NULL,
    idempotency_key VARCHAR(128) NULL,
    idempotency_payload_hash VARCHAR(128) NULL,
    reason TEXT NOT NULL,
    evidence_url VARCHAR(500) NULL,
    requested_adjustment_amount DECIMAL(14,2) NULL CHECK (requested_adjustment_amount IS NULL OR requested_adjustment_amount > 0),
    approved_adjustment_amount DECIMAL(14,2) NULL CHECK (approved_adjustment_amount IS NULL OR approved_adjustment_amount >= 0),
    status VARCHAR(30) NOT NULL DEFAULT 'SUBMITTED'
        CHECK (status IN ('SUBMITTED', 'IN_REVIEW', 'ACCEPTED', 'REJECTED')),
    resolution_mode VARCHAR(40) NULL
        CHECK (resolution_mode IS NULL OR resolution_mode IN ('PRE_CUTOFF_WAIVER', 'POST_CUTOFF_ADJUSTMENT', 'SETTLED_REFUND_REQUESTED', 'NONE')),
    pre_cutoff_waived_amount DECIMAL(14,2) NOT NULL DEFAULT 0 CHECK (pre_cutoff_waived_amount >= 0),
    outstanding_adjustment_amount DECIMAL(14,2) NOT NULL DEFAULT 0 CHECK (outstanding_adjustment_amount >= 0),
    refund_request_id UUID NULL,
    refund_status_snapshot VARCHAR(50) NULL,
    assigned_operator_id UUID NULL,
    escalated_to_owner BOOLEAN NOT NULL DEFAULT FALSE,
    decision_note TEXT NULL,
    decided_by UUID NULL,
    decided_at TIMESTAMPTZ NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    version INT NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS financial_appeal_history (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    appeal_id UUID NOT NULL REFERENCES financial_appeals(id) ON DELETE CASCADE,
    actor_id UUID NOT NULL,
    actor_role VARCHAR(40) NOT NULL,
    from_status VARCHAR(30) NULL,
    to_status VARCHAR(30) NOT NULL,
    action VARCHAR(60) NOT NULL,
    note TEXT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_reservations_tenant_site ON reservations(tenant_id, site_id);

CREATE INDEX IF NOT EXISTS idx_reservations_account ON reservations(account_id);

CREATE INDEX IF NOT EXISTS idx_reservations_status_times ON reservations(status, expected_start_time, expected_end_time);

CREATE INDEX IF NOT EXISTS idx_reservations_plate ON reservations(normalized_plate);

CREATE INDEX IF NOT EXISTS idx_reservation_cancellation_requests_reservation
    ON reservation_cancellation_requests(reservation_id, admitted_at DESC);

CREATE INDEX IF NOT EXISTS idx_pass_subscription_requests_due
    ON pass_subscription_requests(state, next_action_at);

CREATE INDEX IF NOT EXISTS idx_operational_incidents_site ON operational_incidents(site_id, status, receipt_time DESC);

CREATE UNIQUE INDEX IF NOT EXISTS uq_operational_incidents_idempotency
    ON operational_incidents(site_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_operational_incident_history_incident
    ON operational_incident_history(incident_id, occurred_at ASC);

CREATE INDEX IF NOT EXISTS idx_violation_findings_site
    ON violation_findings(site_id, status, receipt_time DESC);

CREATE UNIQUE INDEX IF NOT EXISTS uq_violation_findings_idempotency
    ON violation_findings(site_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_slot_override_audits_site
    ON slot_override_audits(site_id, created_at DESC);

CREATE UNIQUE INDEX IF NOT EXISTS uq_slot_override_audits_idempotency
    ON slot_override_audits(site_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_conflict_recovery_records_site
    ON conflict_recovery_records(site_id, reservation_id, created_at DESC);

CREATE UNIQUE INDEX IF NOT EXISTS uq_conflict_recovery_records_idempotency
    ON conflict_recovery_records(site_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_session_fines_session ON session_fines(session_id, status);

CREATE INDEX IF NOT EXISTS idx_session_fines_account ON session_fines(account_id, status);

CREATE INDEX IF NOT EXISTS idx_session_checkout_prep_session ON session_checkout_preparations(session_id, cutoff_at DESC);

CREATE UNIQUE INDEX IF NOT EXISTS uq_session_checkout_prep_order ON session_checkout_preparations(payment_order_id) WHERE payment_order_id IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_financial_appeals_driver ON financial_appeals(driver_account_id, created_at DESC);

CREATE INDEX IF NOT EXISTS idx_financial_appeals_site ON financial_appeals(site_id, status, created_at DESC);

CREATE UNIQUE INDEX IF NOT EXISTS uq_financial_appeals_idempotency
    ON financial_appeals(driver_account_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

CREATE UNIQUE INDEX IF NOT EXISTS uq_financial_appeals_target_active
    ON financial_appeals(driver_account_id, target_type, target_id);

CREATE INDEX IF NOT EXISTS idx_financial_appeal_history_appeal ON financial_appeal_history(appeal_id, created_at ASC);

COMMIT;
