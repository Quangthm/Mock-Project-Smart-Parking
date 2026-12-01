-- Idempotent migration for OperationsDb (Part D / SPARK-335):
-- Adds session_fines, session_checkout_preparations (durable pre-payment cutoff),
-- financial_appeals, and financial_appeal_history.
BEGIN;
SET LOCAL lock_timeout = '5s';
SET LOCAL statement_timeout = '30s';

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
CREATE INDEX IF NOT EXISTS idx_session_fines_session ON session_fines(session_id, status);
CREATE INDEX IF NOT EXISTS idx_session_fines_account ON session_fines(account_id, status);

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
CREATE INDEX IF NOT EXISTS idx_session_checkout_prep_session ON session_checkout_preparations(session_id, cutoff_at DESC);
CREATE UNIQUE INDEX IF NOT EXISTS uq_session_checkout_prep_order ON session_checkout_preparations(payment_order_id) WHERE payment_order_id IS NOT NULL;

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
CREATE INDEX IF NOT EXISTS idx_financial_appeals_driver ON financial_appeals(driver_account_id, created_at DESC);
CREATE INDEX IF NOT EXISTS idx_financial_appeals_site ON financial_appeals(site_id, status, created_at DESC);
CREATE UNIQUE INDEX IF NOT EXISTS uq_financial_appeals_idempotency
    ON financial_appeals(driver_account_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;
CREATE UNIQUE INDEX IF NOT EXISTS uq_financial_appeals_target_active
    ON financial_appeals(driver_account_id, target_type, target_id);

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
CREATE INDEX IF NOT EXISTS idx_financial_appeal_history_appeal ON financial_appeal_history(appeal_id, created_at ASC);

COMMIT;
