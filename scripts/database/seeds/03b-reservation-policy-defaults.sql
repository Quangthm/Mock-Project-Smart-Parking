-- Initial platform reservation policy. Ordinary callers retain current-time, insert-only behavior.
\if :{?mvp_effective_from}
    \if :{?mvp_plan_only}
    \else
        \set mvp_plan_only false
    \endif
    \if :mvp_plan_only
        BEGIN READ ONLY;
    \else
        BEGIN;
        SET LOCAL lock_timeout TO '5s';
        SELECT pg_advisory_xact_lock(hashtextextended('reservation-policy-compatibility/v1',7));
        LOCK TABLE public.operational_policies, public.operational_policy_drafts, public.reservations,
            public.reservation_terms, public.reservation_requests, public.parking_sessions, public.slot_allocations,
            public.reservation_cancellation_evidence, public.reservation_admission_sagas IN SHARE ROW EXCLUSIVE MODE;
    \endif
    SELECT :'mvp_effective_from'::timestamptz AS initial_start \gset
\else
    SELECT CURRENT_TIMESTAMP AS initial_start \gset
\endif

SELECT to_jsonb(defaults) AS initial_policy FROM (SELECT
    '27300000-0000-4000-8000-000000000001'::uuid AS id,
    NULL::uuid AS tenant_id, NULL::uuid AS site_id, 1 AS version, true AS is_active,
    :'initial_start'::timestamptz AS effective_from, NULL::timestamptz AS effective_until,
    NULL::boolean AS arrival_late_tolerance_enabled, 15 AS arrival_late_tolerance_minutes,
    5 AS payment_hold_duration_minutes, 15 AS min_reservation_duration_minutes, 24 AS max_reservation_duration_hours,
    7 AS max_advance_booking_days, 0 AS inter_booking_buffer_minutes, 4 AS reservation_protection_window_hours,
    60 AS allocation_lead_time_minutes, 15 AS facility_failure_refund_lead_minutes, 4 AS occupancy_validity_timespan_hours,
    2 AS rapid_cancellation_count, 15 AS rapid_cancellation_window_minutes, 180 AS rapid_cancellation_restriction_minutes,
    5 AS daily_cancellation_limit, 'Asia/Ho_Chi_Minh'::text AS cancellation_timezone,
    '{"ARRIVAL_LATE_TOLERANCE":{"minimum":15,"maximum":30}}'::jsonb AS override_bounds
) defaults \gset

\if :{?mvp_effective_from}
    SELECT set_config('mvp.initial_policy', :'initial_policy', true) AS mvp_initial_policy \gset
    DO $mvp$
    DECLARE
        proposed public.operational_policies := jsonb_populate_record(NULL::public.operational_policies,
            current_setting('mvp.initial_policy')::jsonb);
        site public.operational_policies;
        key text;
    BEGIN
        IF current_database()<>'smartpark_operations' OR current_user<>'smartpark_operations'
            OR current_setting('server_version_num')::int/10000<>16 OR NOT isfinite(proposed.effective_from)
            OR proposed.effective_from>CURRENT_TIMESTAMP
            OR EXISTS (SELECT FROM pg_stat_activity WHERE datname=current_database()
                AND pid<>pg_backend_pid() AND backend_type='client backend') THEN
            RAISE EXCEPTION 'MVP platform initialization requires the verified quiescent local Operations database and a finite effective start at or before now';
        END IF;
        IF EXISTS (SELECT FROM public.operational_policies WHERE tenant_id IS NULL OR site_id IS NULL)
            OR EXISTS (SELECT FROM public.operational_policy_drafts)
            OR EXISTS (SELECT FROM public.reservations)
            OR EXISTS (SELECT FROM public.reservation_terms)
            OR EXISTS (SELECT FROM public.reservation_requests)
            OR EXISTS (SELECT FROM public.parking_sessions)
            OR EXISTS (SELECT FROM public.slot_allocations)
            OR EXISTS (SELECT FROM public.reservation_cancellation_evidence)
            OR EXISTS (SELECT FROM public.reservation_admission_sagas) THEN
            RAISE EXCEPTION 'MVP platform initialization stopped: policy history, drafts or dependent Operations evidence exists. Preserve it and inspect the target.';
        END IF;

        -- The only bound in these official defaults is late tolerance. Compare stored
        -- units for equality. Reallocation retains the production legacy fallback.
        FOR site IN SELECT * FROM public.operational_policies WHERE is_active
            AND (effective_until IS NULL OR proposed.effective_from < effective_until)
        LOOP
            FOREACH key IN ARRAY ARRAY['min_reservation_duration_minutes','max_reservation_duration_hours',
                'max_advance_booking_days','inter_booking_buffer_minutes','payment_hold_duration_minutes',
                'reservation_protection_window_hours','allocation_lead_time_minutes',
                'facility_failure_refund_lead_minutes','occupancy_validity_timespan_hours']
            LOOP
                IF to_jsonb(site)->>key IS NOT NULL AND to_jsonb(site)->>key IS DISTINCT FROM to_jsonb(proposed)->>key THEN
                    RAISE EXCEPTION 'MVP initial platform policy blocked by site % revision % v%: %=% differs from platform % and has no approved override bound. Reconcile the site policy separately.',
                        site.site_id, site.id, site.version, key, to_jsonb(site)->>key, to_jsonb(proposed)->>key;
                END IF;
            END LOOP;
            IF site.arrival_late_tolerance_minutes IS NOT NULL
                AND site.arrival_late_tolerance_minutes <> proposed.arrival_late_tolerance_minutes
                AND NOT coalesce(site.arrival_late_tolerance_minutes BETWEEN
                    (proposed.override_bounds#>>'{ARRIVAL_LATE_TOLERANCE,minimum}')::int
                    AND (proposed.override_bounds#>>'{ARRIVAL_LATE_TOLERANCE,maximum}')::int,false) THEN
                RAISE EXCEPTION 'MVP initial platform policy blocked by site % revision % v%: arrival_late_tolerance_minutes=% is outside the approved bound.',
                    site.site_id, site.id, site.version, site.arrival_late_tolerance_minutes;
            END IF;
            IF site.driver_reallocation_request_limit NOT BETWEEN 0 AND 5
                OR coalesce(site.max_reservation_duration_hours,proposed.max_reservation_duration_hours)*60::bigint <
                   coalesce(site.min_reservation_duration_minutes,proposed.min_reservation_duration_minutes) THEN
                RAISE EXCEPTION 'MVP initial platform policy blocked by site % revision % v%: incompatible reallocation limit or composed duration.',
                    site.site_id, site.id, site.version;
            END IF;
        END LOOP;
    END $mvp$;
    \if :mvp_plan_only
        SELECT :'initial_policy';
        ROLLBACK;
        \quit
    \endif
    SELECT (:'initial_policy'::jsonb =
        convert_from(decode(:'mvp_expected_policy','base64'),'UTF8')::jsonb) AS initial_policy_matches_plan \gset
    \if :initial_policy_matches_plan
    \else
        \echo 'Official initial platform policy changed after fixture planning.'
        ROLLBACK;
        \quit 1
    \endif
    \set initial_note 'MVP-SEED-V1 synthetic initial policy validity'
\else
    \set initial_note ''
\endif

INSERT INTO operational_policies (
    id, tenant_id, site_id, version, is_active, effective_from, effective_until,
    arrival_late_tolerance_enabled, arrival_late_tolerance_minutes,
    payment_hold_duration_minutes, min_reservation_duration_minutes, max_reservation_duration_hours,
    max_advance_booking_days, inter_booking_buffer_minutes, reservation_protection_window_hours,
    allocation_lead_time_minutes, facility_failure_refund_lead_minutes, occupancy_validity_timespan_hours,
    rapid_cancellation_count, rapid_cancellation_window_minutes, rapid_cancellation_restriction_minutes,
    daily_cancellation_limit, cancellation_timezone, override_bounds, publish_note
)
SELECT id, tenant_id, site_id, version, is_active, effective_from, effective_until,
    arrival_late_tolerance_enabled, arrival_late_tolerance_minutes,
    payment_hold_duration_minutes, min_reservation_duration_minutes, max_reservation_duration_hours,
    max_advance_booking_days, inter_booking_buffer_minutes, reservation_protection_window_hours,
    allocation_lead_time_minutes, facility_failure_refund_lead_minutes, occupancy_validity_timespan_hours,
    rapid_cancellation_count, rapid_cancellation_window_minutes, rapid_cancellation_restriction_minutes,
    daily_cancellation_limit, cancellation_timezone, override_bounds, nullif(:'initial_note','')
FROM jsonb_populate_record(NULL::operational_policies, :'initial_policy'::jsonb)
ON CONFLICT (id) DO NOTHING;
\if :{?mvp_effective_from}
    SELECT (to_jsonb(p) @> :'initial_policy'::jsonb AND p.publish_note=:'initial_note') AS initial_policy_verified
    FROM public.operational_policies p WHERE p.id=(:'initial_policy'::jsonb->>'id')::uuid \gset
    \if :initial_policy_verified
        COMMIT;
    \else
        ROLLBACK;
        \quit 1
    \endif
\endif
