-- Local demo financial terms for the monthly pass owned by OperationService.
BEGIN;

DO $$
BEGIN
    IF current_database() <> 'smartpark_payment' OR current_user <> 'smartpark_payment' THEN
        RAISE EXCEPTION 'Unexpected database identity for Payment pass seed';
    END IF;
END
$$;

INSERT INTO subscription_financial_terms (
    id, tenant_id, site_id, plan_id, product_type, active_revision,
    currency, is_active, created_by, created_at, updated_at
)
VALUES (
    :'financial_term_id'::uuid,
    :'tenant_id'::uuid,
    :'site_id'::uuid,
    :'plan_id'::uuid,
    'MONTHLY',
    1,
    'VND',
    TRUE,
    :'actor_id'::uuid,
    CURRENT_TIMESTAMP,
    CURRENT_TIMESTAMP
)
ON CONFLICT (id) DO NOTHING;

INSERT INTO subscription_financial_term_revisions (
    id, financial_term_id, plan_id, plan_revision, revision_number,
    vehicle_prices, refund_policy, effective_from, effective_to,
    idempotency_key, idempotency_payload_hash, created_by, created_at
)
VALUES (
    :'financial_revision_id'::uuid,
    :'financial_term_id'::uuid,
    :'plan_id'::uuid,
    1,
    1,
    jsonb_build_array(
        jsonb_build_object('vehicleType', 'CAR', 'fullPeriodPrice', :'car_price'::numeric),
        jsonb_build_object('vehicleType', 'MOTORCYCLE', 'fullPeriodPrice', :'motorcycle_price'::numeric)
    ),
    '{"voluntaryBeforeStartPercent":100,"voluntaryInPeriodPercent":50,"facilityClosurePercent":100,"roundingMode":"HALF_UP_THOUSAND"}'::jsonb,
    CURRENT_TIMESTAMP,
    NULL,
    'demo-monthly-pass-financial-v1',
    NULL,
    :'actor_id'::uuid,
    CURRENT_TIMESTAMP
)
ON CONFLICT (id) DO NOTHING;

INSERT INTO policy_revisions (
    id, policy_id, policy_type, revision_number, effective_from, effective_to,
    scope_type, scope_id, policy_values, created_by, created_at
)
SELECT
    :'policy_revision_id'::uuid,
    :'financial_term_id'::uuid,
    'SUBSCRIPTION',
    1,
    r.effective_from,
    NULL,
    'SITE',
    :'site_id'::uuid,
    jsonb_build_object(
        'financialTermId', :'financial_term_id'::uuid,
        'siteId', :'site_id'::uuid,
        'planId', :'plan_id'::uuid,
        'planRevision', 1,
        'financialTermRevision', 1,
        'productType', 'MONTHLY',
        'currency', 'VND',
        'vehiclePrices', r.vehicle_prices,
        'refundPolicy', r.refund_policy
    ),
    :'actor_id'::uuid,
    r.created_at
FROM subscription_financial_term_revisions r
WHERE r.id = :'financial_revision_id'::uuid
ON CONFLICT (id) DO NOTHING;

COMMIT;
