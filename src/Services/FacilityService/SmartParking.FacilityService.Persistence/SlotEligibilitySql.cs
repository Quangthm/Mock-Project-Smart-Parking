namespace SmartParking.FacilityService.Persistence;

// Both reads supply a non-deleted parking_slots row named s and bind @start and @end.
// A null end checks restrictions at the instant. Booking checks always bind both ends.
internal static class SlotEligibilitySql
{
    public const string Decision = """
        CROSS JOIN LATERAL (
            WITH RECURSIVE ancestors AS (
                SELECT u.id,u.parent_id,u.site_id,u.tenant_id,u.deleted_at
                FROM spatial_units u WHERE u.id=s.spatial_unit_id
                UNION ALL
                SELECT u.id,u.parent_id,u.site_id,u.tenant_id,u.deleted_at
                FROM spatial_units u JOIN ancestors a ON u.id=a.parent_id
            ) CYCLE id SET cyclic USING ancestry,
            maintenance_windows AS (
                SELECT w.* FROM structure_maintenance_windows w
                WHERE w.site_id=s.site_id AND w.cancelled_at IS NULL
                    AND CASE WHEN @end IS NULL THEN w.service_window @> @start
                        ELSE w.service_window && tstzrange(@start,@end,'[)') END
                    AND (
                        (w.unit_id IS NULL AND w.slot_id IS NULL)
                        OR w.slot_id=s.id
                        OR (w.slot_id IS NULL AND w.unit_id IS NOT NULL AND (
                            EXISTS (SELECT 1 FROM ancestors a WHERE a.id=w.unit_id)
                            OR NOT EXISTS (
                                SELECT 1 FROM spatial_units mu
                                WHERE mu.id=w.unit_id AND mu.site_id=s.site_id AND mu.tenant_id=s.tenant_id
                            )
                        ))
                    )
            ), emergency_restrictions AS (
                SELECT r.* FROM structure_emergency_restrictions r
                WHERE r.site_id=s.site_id AND r.released_at IS NULL
                    AND (
                        (r.effective_until IS NOT NULL AND r.effective_until<=r.effective_from)
                        OR CASE WHEN @end IS NULL
                            THEN r.effective_from<=@start AND (r.effective_until IS NULL OR r.effective_until>@start)
                            ELSE r.effective_from<@end AND (r.effective_until IS NULL OR r.effective_until>@start)
                        END
                    )
                    AND (
                        r.scope='SITE'
                        OR r.slot_id=s.id
                        OR (r.scope='SLOT' AND r.slot_id IS NULL)
                        OR (r.scope='UNIT' AND r.slot_id IS NULL AND (
                            (r.unit_id IS NOT NULL AND EXISTS (SELECT 1 FROM ancestors a WHERE a.id=r.unit_id))
                            OR r.unit_id IS NULL
                            OR NOT EXISTS (
                                SELECT 1 FROM spatial_units ru
                                WHERE ru.id=r.unit_id AND ru.site_id=s.site_id AND ru.tenant_id=s.tenant_id
                            )
                        ))
                        OR r.scope NOT IN ('SITE','UNIT','SLOT')
                    )
            ), compatibility AS (
                SELECT
                    COALESCE(bool_or(c.vehicle_type='CAR'), s.supported_vehicle_type='CAR') AS car,
                    COALESCE(bool_or(c.vehicle_type<>'CAR'), s.supported_vehicle_type<>'CAR') AS has_other,
                    bool_or(c.site_id<>s.site_id OR c.tenant_id<>s.tenant_id) AS wrong_scope
                FROM slot_compatibilities c WHERE c.slot_id=s.id
            )
            SELECT
                compatibility.car,
                CASE
                    WHEN compatibility.car IS NULL THEN NULL
                    WHEN compatibility.car AND NOT COALESCE(compatibility.has_other,false) THEN true
                    ELSE false
                END AS exclusive_car,
                COALESCE(compatibility.wrong_scope,false)
                    OR (COALESCE(compatibility.car,false) AND COALESCE(compatibility.has_other,false)) AS category_conflict,
                CASE
                    WHEN p.id IS NULL OR t.id IS NULL OR s.site_id='00000000-0000-0000-0000-000000000000'
                        OR s.tenant_id='00000000-0000-0000-0000-000000000000'
                        OR NOT EXISTS (SELECT 1 FROM ancestors WHERE parent_id IS NULL)
                        OR EXISTS (SELECT 1 FROM ancestors WHERE cyclic OR site_id<>s.site_id OR tenant_id<>s.tenant_id)
                        OR compatibility.wrong_scope THEN NULL
                    WHEN p.deleted_at IS NOT NULL OR t.deleted_at IS NOT NULL
                        OR p.status<>'ACTIVE' OR t.status<>'ACTIVE'
                        OR EXISTS (SELECT 1 FROM ancestors WHERE deleted_at IS NOT NULL)
                        OR s.physical_state IN ('MAINTENANCE','UNAVAILABLE') THEN false
                    WHEN EXISTS (SELECT 1 FROM maintenance_windows w WHERE w.tenant_id=s.tenant_id
                        AND w.enforcement_state='acknowledged'
                        AND lower_inc(w.service_window) AND NOT upper_inc(w.service_window) AND NOT upper_inf(w.service_window)
                        AND (
                            (w.unit_id IS NULL AND w.slot_id IS NULL)
                            OR (w.slot_id=s.id AND w.unit_id IS NOT NULL)
                            OR (w.slot_id IS NULL AND w.unit_id IS NOT NULL AND EXISTS (SELECT 1 FROM ancestors a WHERE a.id=w.unit_id))
                        ))
                        THEN false
                    WHEN EXISTS (SELECT 1 FROM emergency_restrictions r WHERE r.tenant_id=s.tenant_id
                        AND r.mode IN ('EMERGENCY','FORCED_MAINTENANCE')
                        AND (r.effective_until IS NULL OR r.effective_until>r.effective_from)
                        AND (
                            (r.scope='SITE' AND r.unit_id IS NULL AND r.slot_id IS NULL)
                            OR (r.scope='SLOT' AND r.slot_id=s.id AND r.unit_id IS NOT NULL)
                            OR (r.scope='UNIT' AND r.slot_id IS NULL AND r.unit_id IS NOT NULL AND EXISTS (SELECT 1 FROM ancestors a WHERE a.id=r.unit_id))
                        ))
                        THEN false
                    WHEN s.physical_state='UNKNOWN'
                        OR EXISTS (SELECT 1 FROM maintenance_windows)
                        OR EXISTS (SELECT 1 FROM emergency_restrictions)
                        THEN NULL
                    ELSE true
                END AS structural_eligible,
                CASE
                    WHEN p.id IS NULL OR t.id IS NULL OR s.site_id='00000000-0000-0000-0000-000000000000'
                        OR s.tenant_id='00000000-0000-0000-0000-000000000000'
                        OR NOT EXISTS (SELECT 1 FROM ancestors WHERE parent_id IS NULL)
                        OR EXISTS (SELECT 1 FROM ancestors WHERE cyclic OR site_id<>s.site_id OR tenant_id<>s.tenant_id)
                        OR compatibility.wrong_scope THEN NULL
                    WHEN s.reservation_state='BACKUP' THEN true
                    WHEN s.reservation_state IS NULL OR s.reservation_state IN ('UNRESERVED','RESERVED','PROTECTED') THEN false
                    ELSE NULL
                END AS fixed_backup,
                CASE
                    WHEN p.id IS NULL OR t.id IS NULL OR s.site_id='00000000-0000-0000-0000-000000000000'
                        OR s.tenant_id='00000000-0000-0000-0000-000000000000'
                        OR NOT EXISTS (SELECT 1 FROM ancestors WHERE parent_id IS NULL)
                        OR EXISTS (SELECT 1 FROM ancestors WHERE cyclic OR site_id<>s.site_id OR tenant_id<>s.tenant_id)
                        OR compatibility.wrong_scope THEN 'DEPENDENCY_UNAVAILABLE'
                    WHEN p.deleted_at IS NOT NULL OR t.deleted_at IS NOT NULL
                        OR p.status<>'ACTIVE' OR t.status<>'ACTIVE'
                        OR EXISTS (SELECT 1 FROM ancestors WHERE deleted_at IS NOT NULL)
                        OR s.physical_state IN ('MAINTENANCE','UNAVAILABLE') OR s.reservation_state='BACKUP'
                        OR NOT COALESCE(compatibility.car,false) THEN 'INELIGIBLE'
                    WHEN EXISTS (SELECT 1 FROM maintenance_windows w WHERE w.tenant_id=s.tenant_id
                        AND w.enforcement_state='acknowledged'
                        AND lower_inc(w.service_window) AND NOT upper_inc(w.service_window) AND NOT upper_inf(w.service_window)
                        AND (
                            (w.unit_id IS NULL AND w.slot_id IS NULL)
                            OR (w.slot_id=s.id AND w.unit_id IS NOT NULL)
                            OR (w.slot_id IS NULL AND w.unit_id IS NOT NULL AND EXISTS (SELECT 1 FROM ancestors a WHERE a.id=w.unit_id))
                        ))
                        THEN 'INELIGIBLE'
                    WHEN EXISTS (SELECT 1 FROM emergency_restrictions r WHERE r.tenant_id=s.tenant_id
                        AND r.mode IN ('EMERGENCY','FORCED_MAINTENANCE')
                        AND (r.effective_until IS NULL OR r.effective_until>r.effective_from)
                        AND (
                            (r.scope='SITE' AND r.unit_id IS NULL AND r.slot_id IS NULL)
                            OR (r.scope='SLOT' AND r.slot_id=s.id AND r.unit_id IS NOT NULL)
                            OR (r.scope='UNIT' AND r.slot_id IS NULL AND r.unit_id IS NOT NULL AND EXISTS (SELECT 1 FROM ancestors a WHERE a.id=r.unit_id))
                        ))
                        THEN 'INELIGIBLE'
                    WHEN s.physical_state='UNKNOWN'
                        OR EXISTS (SELECT 1 FROM maintenance_windows)
                        OR EXISTS (SELECT 1 FROM emergency_restrictions)
                        THEN 'DEPENDENCY_UNAVAILABLE'
                    ELSE 'ELIGIBLE'
                END AS outcome
            FROM compatibility
            LEFT JOIN parking_sites p ON p.id=s.site_id AND p.tenant_id=s.tenant_id
            LEFT JOIN tenants t ON t.id=s.tenant_id
        ) eligibility
        """;

    // Discovery reads bind @vehicleType ('CAR' or 'MOTORCYCLE') alongside @start and @end,
    // keeping Decision CAR-only and parameter-compatible with ReservationSlotReader.
    public const string DiscoveryDecision = """
        CROSS JOIN LATERAL (
            WITH RECURSIVE ancestors AS (
                SELECT u.id,u.parent_id,u.site_id,u.tenant_id,u.deleted_at
                FROM spatial_units u WHERE u.id=s.spatial_unit_id
                UNION ALL
                SELECT u.id,u.parent_id,u.site_id,u.tenant_id,u.deleted_at
                FROM spatial_units u JOIN ancestors a ON u.id=a.parent_id
            ) CYCLE id SET cyclic USING ancestry,
            maintenance_windows AS (
                SELECT w.* FROM structure_maintenance_windows w
                WHERE w.site_id=s.site_id AND w.cancelled_at IS NULL
                    AND CASE WHEN @end IS NULL THEN w.service_window @> @start
                        ELSE w.service_window && tstzrange(@start,@end,'[)') END
                    AND (
                        (w.unit_id IS NULL AND w.slot_id IS NULL)
                        OR w.slot_id=s.id
                        OR (w.slot_id IS NULL AND w.unit_id IS NOT NULL AND (
                            EXISTS (SELECT 1 FROM ancestors a WHERE a.id=w.unit_id)
                            OR NOT EXISTS (
                                SELECT 1 FROM spatial_units mu
                                WHERE mu.id=w.unit_id AND mu.site_id=s.site_id AND mu.tenant_id=s.tenant_id
                            )
                        ))
                    )
            ), emergency_restrictions AS (
                SELECT r.* FROM structure_emergency_restrictions r
                WHERE r.site_id=s.site_id AND r.released_at IS NULL
                    AND (
                        (r.effective_until IS NOT NULL AND r.effective_until<=r.effective_from)
                        OR CASE WHEN @end IS NULL
                            THEN r.effective_from<=@start AND (r.effective_until IS NULL OR r.effective_until>@start)
                            ELSE r.effective_from<@end AND (r.effective_until IS NULL OR r.effective_until>@start)
                        END
                    )
                    AND (
                        r.scope='SITE'
                        OR r.slot_id=s.id
                        OR (r.scope='SLOT' AND r.slot_id IS NULL)
                        OR (r.scope='UNIT' AND r.slot_id IS NULL AND (
                            (r.unit_id IS NOT NULL AND EXISTS (SELECT 1 FROM ancestors a WHERE a.id=r.unit_id))
                            OR r.unit_id IS NULL
                            OR NOT EXISTS (
                                SELECT 1 FROM spatial_units ru
                                WHERE ru.id=r.unit_id AND ru.site_id=s.site_id AND ru.tenant_id=s.tenant_id
                            )
                        ))
                        OR r.scope NOT IN ('SITE','UNIT','SLOT')
                    )
            ), compatibility AS (
                SELECT
                    COALESCE(bool_or(c.vehicle_type=@vehicleType), s.supported_vehicle_type=@vehicleType) AS target_match,
                    COALESCE(bool_or(c.vehicle_type<>@vehicleType), s.supported_vehicle_type<>@vehicleType) AS has_other,
                    bool_or(c.site_id<>s.site_id OR c.tenant_id<>s.tenant_id) AS wrong_scope
                FROM slot_compatibilities c WHERE c.slot_id=s.id
            )
            SELECT
                CASE
                    WHEN compatibility.target_match IS NULL THEN NULL
                    WHEN compatibility.target_match AND NOT COALESCE(compatibility.has_other,false) THEN true
                    ELSE false
                END AS exclusive_target,
                COALESCE(compatibility.wrong_scope,false)
                    OR (COALESCE(compatibility.target_match,false) AND COALESCE(compatibility.has_other,false)) AS category_conflict,
                CASE
                    WHEN p.id IS NULL OR t.id IS NULL OR s.site_id='00000000-0000-0000-0000-000000000000'
                        OR s.tenant_id='00000000-0000-0000-0000-000000000000'
                        OR NOT EXISTS (SELECT 1 FROM ancestors WHERE parent_id IS NULL)
                        OR EXISTS (SELECT 1 FROM ancestors WHERE cyclic OR site_id<>s.site_id OR tenant_id<>s.tenant_id)
                        OR compatibility.wrong_scope THEN NULL
                    WHEN p.deleted_at IS NOT NULL OR t.deleted_at IS NOT NULL
                        OR p.status<>'ACTIVE' OR t.status<>'ACTIVE'
                        OR EXISTS (SELECT 1 FROM ancestors WHERE deleted_at IS NOT NULL)
                        OR s.physical_state IN ('MAINTENANCE','UNAVAILABLE') THEN false
                    WHEN EXISTS (SELECT 1 FROM maintenance_windows w WHERE w.tenant_id=s.tenant_id
                        AND w.enforcement_state='acknowledged'
                        AND lower_inc(w.service_window) AND NOT upper_inc(w.service_window) AND NOT upper_inf(w.service_window)
                        AND (
                            (w.unit_id IS NULL AND w.slot_id IS NULL)
                            OR (w.slot_id=s.id AND w.unit_id IS NOT NULL)
                            OR (w.slot_id IS NULL AND w.unit_id IS NOT NULL AND EXISTS (SELECT 1 FROM ancestors a WHERE a.id=w.unit_id))
                        ))
                        THEN false
                    WHEN EXISTS (SELECT 1 FROM emergency_restrictions r WHERE r.tenant_id=s.tenant_id
                        AND r.mode IN ('EMERGENCY','FORCED_MAINTENANCE')
                        AND (r.effective_until IS NULL OR r.effective_until>r.effective_from)
                        AND (
                            (r.scope='SITE' AND r.unit_id IS NULL AND r.slot_id IS NULL)
                            OR (r.scope='SLOT' AND r.slot_id=s.id AND r.unit_id IS NOT NULL)
                            OR (r.scope='UNIT' AND r.slot_id IS NULL AND r.unit_id IS NOT NULL AND EXISTS (SELECT 1 FROM ancestors a WHERE a.id=r.unit_id))
                        ))
                        THEN false
                    WHEN s.physical_state='UNKNOWN'
                        OR EXISTS (SELECT 1 FROM maintenance_windows)
                        OR EXISTS (SELECT 1 FROM emergency_restrictions)
                        THEN NULL
                    ELSE true
                END AS structural_eligible,
                CASE
                    WHEN p.id IS NULL OR t.id IS NULL OR s.site_id='00000000-0000-0000-0000-000000000000'
                        OR s.tenant_id='00000000-0000-0000-0000-000000000000'
                        OR NOT EXISTS (SELECT 1 FROM ancestors WHERE parent_id IS NULL)
                        OR EXISTS (SELECT 1 FROM ancestors WHERE cyclic OR site_id<>s.site_id OR tenant_id<>s.tenant_id)
                        OR compatibility.wrong_scope THEN NULL
                    WHEN s.reservation_state='BACKUP' THEN true
                    WHEN s.reservation_state IS NULL OR s.reservation_state IN ('UNRESERVED','RESERVED','PROTECTED') THEN false
                    ELSE NULL
                END AS fixed_backup
            FROM compatibility
            LEFT JOIN parking_sites p ON p.id=s.site_id AND p.tenant_id=s.tenant_id
            LEFT JOIN tenants t ON t.id=s.tenant_id
        ) eligibility
        """;
}
