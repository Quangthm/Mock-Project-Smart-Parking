-- Idempotent migration for PaymentDb (Part D / SPARK-335):
-- Extends refund_requests for Appeal-authorized refunds, idempotency,
-- and multi-fine / partial-refund attribution without breaking unique collection_id flows.
BEGIN;
SET LOCAL lock_timeout = '5s';
SET LOCAL statement_timeout = '30s';

ALTER TABLE public.refund_requests
    ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(255) NULL,
    ADD COLUMN IF NOT EXISTS source_reference_type VARCHAR(50) NULL,
    ADD COLUMN IF NOT EXISTS source_reference_id UUID NULL,
    ADD COLUMN IF NOT EXISTS source_collection_id UUID NULL REFERENCES public.payment_transactions(id),
    ADD COLUMN IF NOT EXISTS refund_reason_code VARCHAR(50) NULL;

CREATE UNIQUE INDEX IF NOT EXISTS uq_refund_requests_idempotency_key
    ON public.refund_requests(idempotency_key)
    WHERE idempotency_key IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_refund_requests_source_ref
    ON public.refund_requests(source_reference_type, source_reference_id)
    WHERE source_reference_id IS NOT NULL;

COMMIT;
