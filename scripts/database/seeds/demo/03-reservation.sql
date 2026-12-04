-- Demo reservation/operations seed for ReservationDb.
-- site_capacity_pools has no natural unique constraint, so use explicit existence checks.
-- Match the Facility seed's 48 car spaces and 2 motorcycle capacity units.
-- Preserve existing pool counters and explicitly configured demo reservation quotas.
BEGIN;

INSERT INTO site_capacity_pools (
    tenant_id, site_id, spatial_unit_id, vehicle_type,
    total_capacity, max_reservation_quota
)
SELECT
    :'tenant_id'::uuid,
    :'site_id'::uuid,
    NULL,
    'CAR',
    48,
    4
WHERE NOT EXISTS (
    SELECT 1
    FROM site_capacity_pools
    WHERE tenant_id = :'tenant_id'::uuid
      AND site_id = :'site_id'::uuid
      AND spatial_unit_id IS NULL
      AND vehicle_type = 'CAR'
);

INSERT INTO site_capacity_pools (
    tenant_id, site_id, spatial_unit_id, vehicle_type,
    total_capacity, max_reservation_quota
)
SELECT
    :'tenant_id'::uuid,
    :'site_id'::uuid,
    NULL,
    'MOTORCYCLE',
    2,
    2
WHERE NOT EXISTS (
    SELECT 1
    FROM site_capacity_pools
    WHERE tenant_id = :'tenant_id'::uuid
      AND site_id = :'site_id'::uuid
      AND spatial_unit_id IS NULL
      AND vehicle_type = 'MOTORCYCLE'
);

-- These quotas are demo fixtures. The named-slot admission workflow currently supports CAR.
INSERT INTO reservation_quota_configs (tenant_id, site_id, vehicle_type, max_reservation_quota)
VALUES
    (:'tenant_id'::uuid, :'site_id'::uuid, 'CAR', 4),
    (:'tenant_id'::uuid, :'site_id'::uuid, 'MOTORCYCLE', 2)
ON CONFLICT (tenant_id, site_id, vehicle_type) DO NOTHING;

-- Same inheritance as 05-site-reservation-policy.sql: all numerical overrides are NULL.
-- DEMO-HQ uses the enabled cutoff (including its SPARK-286 no-show fixture).
-- Leave first Platform Policy initialization and its effective date to the platform seed.
INSERT INTO operational_policies (tenant_id, site_id, arrival_late_tolerance_enabled)
SELECT :'tenant_id'::uuid, :'site_id'::uuid, TRUE
WHERE NOT EXISTS (
    SELECT 1
    FROM operational_policies
    WHERE tenant_id = :'tenant_id'::uuid
      AND site_id = :'site_id'::uuid
);

COMMIT;
