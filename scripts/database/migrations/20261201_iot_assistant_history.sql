-- Reviewed opt-in upgrade only: back up IoT data and stop old Assistant instances first.
-- Does not modify rows, tables, columns or retention. Do not auto-apply on app startup.
-- Rollback requires a separate plan once multiple live chats exist; never delete chats
-- to recreate the old single-current unique index.
BEGIN;
SET LOCAL search_path = public, pg_catalog;
SET LOCAL lock_timeout = '5s';
LOCK TABLE assistant_conversations IN SHARE ROW EXCLUSIVE MODE;
DO $migration$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns
        WHERE table_schema='public' AND table_name='assistant_conversations' AND column_name='chat_role')
        OR to_regclass('public.ux_assistant_conversation_client') IS NULL THEN
        RAISE EXCEPTION 'Apply the reviewed current-chat migration before Assistant history.';
    END IF;
END
$migration$;
CREATE INDEX IF NOT EXISTS ix_assistant_conversation_history
    ON assistant_conversations(owner_account_id,chat_role,(COALESCE(last_message_at,created_at)) DESC,id DESC)
    WHERE chat_role IS NOT NULL;
DROP INDEX IF EXISTS ux_assistant_conversation_current;
COMMIT;
