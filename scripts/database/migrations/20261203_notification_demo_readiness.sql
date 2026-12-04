-- Customer demo readiness upgrade. Approved by user after backup on 2026-12-03.

-- Definitions copied from the current service-owned base DDL; never replay the full base.

-- No existing business rows are removed. New incident timestamps are projected from created_at.

BEGIN;

SET LOCAL search_path=public,pg_catalog; SET LOCAL lock_timeout='5s'; SET LOCAL statement_timeout='60s';

DO $guard$ BEGIN IF current_database()<>'smartpark_notification' OR current_user<>'smartpark_notification' THEN RAISE EXCEPTION 'Unexpected DB identity'; END IF; END $guard$;

ALTER TABLE public.support_tickets ADD COLUMN IF NOT EXISTS idempotency_key VARCHAR(128) NULL;

ALTER TABLE public.support_tickets ADD COLUMN IF NOT EXISTS idempotency_payload_hash VARCHAR(128) NULL;

CREATE INDEX IF NOT EXISTS idx_support_tickets_requester ON support_tickets(requester_id, status);

CREATE INDEX IF NOT EXISTS idx_support_tickets_site ON support_tickets(site_id, status);

CREATE INDEX IF NOT EXISTS idx_support_tickets_category ON support_tickets(category, status);

CREATE UNIQUE INDEX IF NOT EXISTS uq_support_tickets_requester_idempotency ON support_tickets(requester_id, idempotency_key) WHERE idempotency_key IS NOT NULL;

COMMIT;
