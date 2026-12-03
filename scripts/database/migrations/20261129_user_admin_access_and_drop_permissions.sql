-- SPARK-237 manual upgrade for an existing UserService (UserDb) database.
-- Back up the target database first, review this script, and rehearse on a copy.
-- This migration is IRREVERSIBLE for the permission arrays: SPARK-237 replaces
-- granular permission arrays with fixed roles plus real tenant/site ownership
-- (no compatibility column, always-true shim or replacement permission table).
-- Administrative restrictions are additive and independent of auth brute-force
-- locked_until and of the onboarding lifecycle status.
-- Do not auto-apply; run only against the explicitly selected database after approval.
BEGIN;
SET LOCAL search_path = public, pg_catalog;
SET LOCAL lock_timeout = '5s';
SET LOCAL statement_timeout = '30s';

-- Step 1: additive administrative restriction columns.
ALTER TABLE public.users
    ADD COLUMN IF NOT EXISTS admin_locked_at TIMESTAMPTZ,
    ADD COLUMN IF NOT EXISTS admin_locked_reason VARCHAR(500),
    ADD COLUMN IF NOT EXISTS admin_disabled_at TIMESTAMPTZ,
    ADD COLUMN IF NOT EXISTS admin_disabled_reason VARCHAR(500);

ALTER TABLE public.accounts
    ADD COLUMN IF NOT EXISTS admin_disabled_at TIMESTAMPTZ,
    ADD COLUMN IF NOT EXISTS admin_disabled_reason VARCHAR(500);

-- Step 2: safe legacy backfill before adding the pairing CHECK constraints.
-- SPARK-237 keeps administrative restrictions in admin_locked_* / admin_disabled_*
-- and lifecycle eligibility in status. UNLOCK_USER / RE_ENABLE_USER /
-- RE_ENABLE_ACCOUNT only clear the admin_* columns and must never overwrite status,
-- so migrated legacy admin-restricted rows are normalized to status = 'ACTIVE'.
-- Idempotent: a second run matches 0 rows because status is already 'ACTIVE'.
-- Never touches brute-force lockouts (locked_until), onboarding gates or rejected rows.
UPDATE public.users
SET admin_locked_at = COALESCE(admin_locked_at, updated_at, CURRENT_TIMESTAMP),
    admin_locked_reason = COALESCE(NULLIF(btrim(admin_locked_reason), ''), 'Legacy admin lock prior to SPARK-237 migration'),
    status = 'ACTIVE'
WHERE deleted_at IS NULL
  AND status = 'LOCKED'
  AND locked_until IS NULL;

UPDATE public.users
SET admin_disabled_at = COALESCE(admin_disabled_at, updated_at, CURRENT_TIMESTAMP),
    admin_disabled_reason = COALESCE(NULLIF(btrim(admin_disabled_reason), ''), 'Legacy inactive user disabled prior to SPARK-237 migration'),
    status = 'ACTIVE'
WHERE deleted_at IS NULL
  AND status = 'INACTIVE';

UPDATE public.accounts
SET admin_disabled_at = COALESCE(admin_disabled_at, updated_at, CURRENT_TIMESTAMP),
    admin_disabled_reason = COALESCE(NULLIF(btrim(admin_disabled_reason), ''), 'Legacy restricted account prior to SPARK-237 migration'),
    status = 'ACTIVE'
WHERE deleted_at IS NULL
  AND status IN ('INACTIVE', 'LOCKED');

-- Step 3: pairing CHECK constraints (idempotent).
DO $constraints$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conrelid = 'public.users'::regclass AND conname = 'chk_users_admin_lock_pair'
    ) THEN
        ALTER TABLE public.users ADD CONSTRAINT chk_users_admin_lock_pair CHECK (
            (admin_locked_at IS NULL AND admin_locked_reason IS NULL)
            OR (admin_locked_at IS NOT NULL AND admin_locked_reason IS NOT NULL AND length(btrim(admin_locked_reason)) > 0));
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conrelid = 'public.users'::regclass AND conname = 'chk_users_admin_disable_pair'
    ) THEN
        ALTER TABLE public.users ADD CONSTRAINT chk_users_admin_disable_pair CHECK (
            (admin_disabled_at IS NULL AND admin_disabled_reason IS NULL)
            OR (admin_disabled_at IS NOT NULL AND admin_disabled_reason IS NOT NULL AND length(btrim(admin_disabled_reason)) > 0));
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conrelid = 'public.accounts'::regclass AND conname = 'chk_accounts_admin_disable_pair'
    ) THEN
        ALTER TABLE public.accounts ADD CONSTRAINT chk_accounts_admin_disable_pair CHECK (
            (admin_disabled_at IS NULL AND admin_disabled_reason IS NULL)
            OR (admin_disabled_at IS NOT NULL AND admin_disabled_reason IS NOT NULL AND length(btrim(admin_disabled_reason)) > 0));
    END IF;
END
$constraints$;

-- Step 4: originating administrative access audit facts.
CREATE TABLE IF NOT EXISTS public.user_access_audit_events (
    event_id UUID PRIMARY KEY,
    actor_user_id UUID NOT NULL REFERENCES public.users(id) ON DELETE RESTRICT,
    actor_role VARCHAR(50) NOT NULL,
    target_user_id UUID NOT NULL REFERENCES public.users(id) ON DELETE RESTRICT,
    target_account_id UUID NULL,
    scope VARCHAR(20) NOT NULL CHECK (scope IN ('USER', 'ACCOUNT')),
    action VARCHAR(30) NOT NULL CHECK (action IN ('LOCK_USER', 'UNLOCK_USER', 'DISABLE_USER', 'RE_ENABLE_USER', 'DISABLE_ACCOUNT', 'RE_ENABLE_ACCOUNT')),
    prior_state JSONB NOT NULL,
    resulting_state JSONB NOT NULL,
    reason VARCHAR(500) NOT NULL CHECK (length(btrim(reason)) > 0),
    idempotency_key VARCHAR(128),
    request_fingerprint VARCHAR(128),
    correlation_id VARCHAR(128),
    revoked_session_count INT NOT NULL DEFAULT 0 CHECK (revoked_session_count >= 0),
    occurred_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_user_access_audit_target_account FOREIGN KEY (target_account_id, target_user_id) REFERENCES public.accounts(id, user_id) ON DELETE RESTRICT,
    CONSTRAINT chk_user_access_audit_scope_target CHECK ((scope = 'USER' AND target_account_id IS NULL) OR (scope = 'ACCOUNT' AND target_account_id IS NOT NULL)),
    CONSTRAINT chk_user_access_audit_scope_action CHECK ((scope = 'USER' AND action IN ('LOCK_USER', 'UNLOCK_USER', 'DISABLE_USER', 'RE_ENABLE_USER')) OR (scope = 'ACCOUNT' AND action IN ('DISABLE_ACCOUNT', 'RE_ENABLE_ACCOUNT')))
);
CREATE INDEX IF NOT EXISTS idx_user_access_audit_target_user ON public.user_access_audit_events (target_user_id, occurred_at);
CREATE INDEX IF NOT EXISTS idx_user_access_audit_target_account ON public.user_access_audit_events (target_account_id, occurred_at) WHERE target_account_id IS NOT NULL;
CREATE UNIQUE INDEX IF NOT EXISTS uq_user_access_audit_idempotency ON public.user_access_audit_events (actor_user_id, idempotency_key) WHERE idempotency_key IS NOT NULL;

-- Step 5: drop permission artifacts (idempotent; dependent CHECKs fall with the column).
ALTER TABLE public.operator_grants DROP CONSTRAINT IF EXISTS operator_grants_permissions_check;
ALTER TABLE public.operator_grants DROP CONSTRAINT IF EXISTS operator_grants_permissions_check1;
ALTER TABLE public.operator_grants DROP CONSTRAINT IF EXISTS operator_grants_permissions_check2;
ALTER TABLE public.operator_grants DROP COLUMN IF EXISTS permissions;
ALTER TABLE public.accounts DROP COLUMN IF EXISTS permissions;

-- Step 6: fail closed if the resulting schema is not the approved one.
DO $check$
DECLARE
    failures TEXT[] := ARRAY[]::TEXT[];
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_attribute
        WHERE attrelid = 'public.users'::regclass AND attname = 'admin_locked_at'
          AND attnum > 0 AND NOT attisdropped
          AND format_type(atttypid, atttypmod) = 'timestamp with time zone'
    ) THEN failures := array_append(failures, 'missing users.admin_locked_at'); END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_attribute
        WHERE attrelid = 'public.users'::regclass AND attname = 'admin_locked_reason'
          AND attnum > 0 AND NOT attisdropped
          AND format_type(atttypid, atttypmod) = 'character varying(500)'
    ) THEN failures := array_append(failures, 'missing users.admin_locked_reason'); END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_attribute
        WHERE attrelid = 'public.users'::regclass AND attname = 'admin_disabled_at'
          AND attnum > 0 AND NOT attisdropped
          AND format_type(atttypid, atttypmod) = 'timestamp with time zone'
    ) THEN failures := array_append(failures, 'missing users.admin_disabled_at'); END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_attribute
        WHERE attrelid = 'public.users'::regclass AND attname = 'admin_disabled_reason'
          AND attnum > 0 AND NOT attisdropped
          AND format_type(atttypid, atttypmod) = 'character varying(500)'
    ) THEN failures := array_append(failures, 'missing users.admin_disabled_reason'); END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_attribute
        WHERE attrelid = 'public.accounts'::regclass AND attname = 'admin_disabled_at'
          AND attnum > 0 AND NOT attisdropped
          AND format_type(atttypid, atttypmod) = 'timestamp with time zone'
    ) THEN failures := array_append(failures, 'missing accounts.admin_disabled_at'); END IF;
    IF NOT EXISTS (
        SELECT 1 FROM pg_attribute
        WHERE attrelid = 'public.accounts'::regclass AND attname = 'admin_disabled_reason'
          AND attnum > 0 AND NOT attisdropped
          AND format_type(atttypid, atttypmod) = 'character varying(500)'
    ) THEN failures := array_append(failures, 'missing accounts.admin_disabled_reason'); END IF;
    IF to_regclass('public.user_access_audit_events') IS NULL THEN
        failures := array_append(failures, 'missing user_access_audit_events');
    END IF;
    IF EXISTS (
        SELECT 1 FROM pg_attribute
        WHERE attrelid = 'public.accounts'::regclass AND attname = 'permissions'
          AND attnum > 0 AND NOT attisdropped
    ) THEN failures := array_append(failures, 'accounts.permissions still present'); END IF;
    IF EXISTS (
        SELECT 1 FROM pg_attribute
        WHERE attrelid = 'public.operator_grants'::regclass AND attname = 'permissions'
          AND attnum > 0 AND NOT attisdropped
    ) THEN failures := array_append(failures, 'operator_grants.permissions still present'); END IF;

    IF cardinality(failures) > 0 THEN
        RAISE EXCEPTION USING
            MESSAGE = 'SPARK-237 migration verification failed',
            DETAIL = array_to_string(failures, E'\n');
    END IF;
END
$check$;

COMMIT;
