-- Idempotent migration for NotificationAuditDb (Part D / SPARK-335):
-- Aligns support_tickets.status CHECK constraint with SRS (WAITING_FOR_CUSTOMER)
-- and adds requester idempotency support.
BEGIN;
SET LOCAL lock_timeout = '5s';
SET LOCAL statement_timeout = '30s';

UPDATE public.support_tickets
SET status = 'WAITING_FOR_CUSTOMER'
WHERE status = 'WAITING_USER';

DO $check$
BEGIN
    IF EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conrelid = 'public.support_tickets'::regclass
          AND conname = 'support_tickets_status_check'
    ) THEN
        ALTER TABLE public.support_tickets DROP CONSTRAINT support_tickets_status_check;
    END IF;

    ALTER TABLE public.support_tickets
        ADD CONSTRAINT support_tickets_status_check
        CHECK (status IN ('OPEN', 'IN_PROGRESS', 'WAITING_FOR_CUSTOMER', 'RESOLVED', 'CLOSED'));
END $check$;

ALTER TABLE public.support_tickets
    ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(128) NULL,
    ADD COLUMN IF NOT EXISTS idempotency_payload_hash VARCHAR(128) NULL;

CREATE UNIQUE INDEX IF NOT EXISTS uq_support_tickets_requester_idempotency
    ON public.support_tickets(requester_id, idempotency_key)
    WHERE idempotency_key IS NOT NULL;

COMMIT;
