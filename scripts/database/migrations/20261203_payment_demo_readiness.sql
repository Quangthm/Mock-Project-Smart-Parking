-- Customer demo readiness upgrade. Approved by user after backup on 2026-12-03.

-- Definitions copied from the current service-owned base DDL; never replay the full base.

-- No existing business rows are removed. New incident timestamps are projected from created_at.

BEGIN;

SET LOCAL search_path=public,pg_catalog; SET LOCAL lock_timeout='5s'; SET LOCAL statement_timeout='60s';

DO $guard$ BEGIN IF current_database()<>'smartpark_payment' OR current_user<>'smartpark_payment' THEN RAISE EXCEPTION 'Unexpected DB identity'; END IF; END $guard$;

ALTER TABLE public.refund_requests ADD COLUMN IF NOT EXISTS source_collection_id UUID NULL REFERENCES payment_transactions(id);

ALTER TABLE public.refund_requests ADD COLUMN IF NOT EXISTS source_reference_type VARCHAR(50) NULL;

ALTER TABLE public.refund_requests ADD COLUMN IF NOT EXISTS source_reference_id UUID NULL;

ALTER TABLE public.refund_requests ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(255) NULL UNIQUE;

ALTER TABLE public.refund_requests ADD COLUMN IF NOT EXISTS refund_reason_code VARCHAR(50) NULL;

CREATE TABLE IF NOT EXISTS checkout_signing_bindings (
    order_code BIGINT PRIMARY KEY CHECK (order_code > 0),
    payment_order_id UUID NOT NULL REFERENCES payment_orders(id) ON DELETE RESTRICT,
    protected_binding TEXT NOT NULL CHECK (length(protected_binding) > 0),
    source VARCHAR(24) NOT NULL CHECK (source IN ('CHECKOUT', 'LEGACY_IMPORT', 'LEGACY_POLICY')),
    evidence_reference VARCHAR(256),
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_checkout_signing_binding_order ON checkout_signing_bindings(payment_order_id);

CREATE INDEX IF NOT EXISTS idx_refund_requests_order ON refund_requests(payment_order_id);

CREATE INDEX IF NOT EXISTS idx_refund_requests_status ON refund_requests(status);

CREATE INDEX IF NOT EXISTS idx_refund_requests_source_ref ON refund_requests(source_reference_type, source_reference_id) WHERE source_reference_id IS NOT NULL;

COMMIT;
