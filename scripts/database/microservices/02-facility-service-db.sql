-- ======================================================================================
-- MICROSERVICE: FACILITY & VISUALIZATION SERVICE DATABASE (FacilityDb)
-- Domain: Physical Infrastructure, Sites, Floors, Zones, Slots, 3D Layout, Static Capacity
-- Message Broker: RabbitMQ + MassTransit
-- Architectural Standard: Clean Architecture / DDD v1.0 RC3
-- ======================================================================================
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";
CREATE EXTENSION IF NOT EXISTS btree_gist;

-- 0. BẢNG DOANH NGHIỆP / TỔ CHỨC (TENANTS)
-- Bản sao cục bộ từ UserDb để FacilityService thực hiện single-connection JOINs (P4)
CREATE TABLE IF NOT EXISTS tenants (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    code VARCHAR(50) NOT NULL,
    name VARCHAR(255) NOT NULL,
    contact_email VARCHAR(255) NOT NULL,
    contact_phone VARCHAR(20) NOT NULL,
    tax_code VARCHAR(50),
    status VARCHAR(50) NOT NULL DEFAULT 'ACTIVE' CHECK (status IN ('ACTIVE', 'INACTIVE', 'SUSPENDED')),
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    deleted_at TIMESTAMPTZ NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS uq_active_tenant_code ON tenants (code) WHERE deleted_at IS NULL;
CREATE INDEX IF NOT EXISTS idx_tenants_status ON tenants (status);

-- 1. BẢNG BÃI ĐỖ XE VẬT LÝ (PARKING SITES)
CREATE TABLE IF NOT EXISTS parking_sites (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    -- Cross-domain Logical Reference to User & Access Service (UserDb)
    tenant_id UUID NOT NULL,
    site_code VARCHAR(50) NOT NULL,
    name VARCHAR(255) NOT NULL,
    address TEXT NOT NULL,
    latitude DECIMAL(10,8),
    longitude DECIMAL(11,8),
    total_physical_capacity INT NOT NULL DEFAULT 0 CHECK (total_physical_capacity >= 0),
    status VARCHAR(50) NOT NULL DEFAULT 'ACTIVE' CHECK (status IN ('PENDING_APPROVAL', 'ACTIVE', 'INACTIVE', 'MAINTENANCE', 'SUSPENDED')),
    lot_type TEXT NULL,
    model_file_name TEXT NULL,
    max_floors INT NULL CHECK (max_floors IS NULL OR max_floors >= 1),
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    deleted_at TIMESTAMPTZ NULL,
    UNIQUE (tenant_id, site_code)
);
-- SPARK-238 site-model additive
-- Additive columns for databases provisioned before the model-derived floor ceiling existed.
-- Idempotent so it is safe on already-current facility-db volumes.
ALTER TABLE parking_sites ADD COLUMN IF NOT EXISTS lot_type TEXT NULL;
ALTER TABLE parking_sites ADD COLUMN IF NOT EXISTS model_file_name TEXT NULL;
ALTER TABLE parking_sites ADD COLUMN IF NOT EXISTS max_floors INT NULL CHECK (max_floors IS NULL OR max_floors >= 1);
-- END SPARK-238 site-model
CREATE UNIQUE INDEX IF NOT EXISTS uq_active_site_code_ci ON parking_sites(tenant_id, upper(site_code)) WHERE deleted_at IS NULL;
CREATE INDEX IF NOT EXISTS idx_parking_sites_tenant_id ON parking_sites(tenant_id);
CREATE INDEX IF NOT EXISTS idx_parking_sites_status ON parking_sites(status);

-- 2. BẢNG ĐƠN VỊ KHÔNG GIAN PHÂN CẤP (SPATIAL UNITS - ZONE, FLOOR, BLOCK)
CREATE TABLE IF NOT EXISTS spatial_units (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL REFERENCES parking_sites(id) ON DELETE CASCADE,
    parent_id UUID REFERENCES spatial_units(id) ON DELETE CASCADE,
    path TEXT NOT NULL,
    unit_type VARCHAR(50) NOT NULL CHECK (unit_type IN ('ZONE', 'FLOOR', 'BLOCK')),
    name VARCHAR(100) NOT NULL,
    max_capacity INT NOT NULL DEFAULT 0 CHECK (max_capacity >= 0),
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    deleted_at TIMESTAMPTZ NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS uq_active_unit_name_ci ON spatial_units(site_id, parent_id, lower(name)) NULLS NOT DISTINCT WHERE deleted_at IS NULL;
CREATE INDEX IF NOT EXISTS idx_spatial_units_tenant_id ON spatial_units(tenant_id);
CREATE INDEX IF NOT EXISTS idx_spatial_units_site_id ON spatial_units(site_id);
CREATE INDEX IF NOT EXISTS idx_spatial_units_parent_id ON spatial_units(parent_id);

-- 3. BẢNG SỨC CHỨA CẤU HÌNH TĨNH THEO LOẠI XE (SPATIAL UNIT CAPACITIES)
-- Facility Service chỉ sở hữu sức chứa thiết kế tĩnh (max_capacity).
-- Dữ liệu động (current_occupied, reserved_count) thuộc về Parking Operations Service.
CREATE TABLE IF NOT EXISTS spatial_unit_capacities (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL REFERENCES parking_sites(id) ON DELETE CASCADE,
    spatial_unit_id UUID NOT NULL REFERENCES spatial_units(id) ON DELETE CASCADE,
    vehicle_type VARCHAR(50) NOT NULL CHECK (vehicle_type IN ('CAR', 'MOTORCYCLE', 'OVERSIZED')),
    max_capacity INT NOT NULL CHECK (max_capacity >= 0),
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE (spatial_unit_id, vehicle_type)
);
CREATE INDEX IF NOT EXISTS idx_spatial_unit_capacities_site ON spatial_unit_capacities (site_id, spatial_unit_id, vehicle_type);
CREATE INDEX IF NOT EXISTS idx_spatial_unit_capacities_unit ON spatial_unit_capacities (spatial_unit_id);

-- 4. BẢNG CHỖ ĐỖ VẬT LÝ (PARKING SLOTS)
-- Thuần túy lưu trữ tài nguyên vật lý, loại ô, tọa độ 3D và trạng thái vật lý.
-- Trạng thái đặt chỗ (RESERVED, PROTECTED, BACKUP) được quản lý bởi Operations Service.
CREATE TABLE IF NOT EXISTS parking_slots (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL REFERENCES parking_sites(id) ON DELETE CASCADE,
    spatial_unit_id UUID NOT NULL REFERENCES spatial_units(id) ON DELETE CASCADE,
    slot_code VARCHAR(50) NOT NULL,
    slot_type VARCHAR(50) NOT NULL DEFAULT 'STANDARD' CHECK (slot_type IN ('STANDARD', 'EV', 'DISABLED', 'VIP')),
    features JSONB,
    coordinates_3d JSONB NULL,
    physical_state VARCHAR(50) NOT NULL DEFAULT 'AVAILABLE' CHECK (physical_state IN ('AVAILABLE', 'OCCUPIED', 'UNKNOWN', 'MAINTENANCE', 'UNAVAILABLE')),
    supported_vehicle_type VARCHAR(20) CHECK (supported_vehicle_type IN ('CAR','MOTORCYCLE','OVERSIZED')),
    reservation_state VARCHAR(20) CHECK (reservation_state IS NULL OR reservation_state IN ('PROTECTED','RESERVED','BACKUP')),
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    deleted_at TIMESTAMPTZ NULL,
    UNIQUE (tenant_id, site_id, slot_code),
    CONSTRAINT ck_deleted_slot_not_occupied CHECK (deleted_at IS NULL OR (physical_state NOT IN ('OCCUPIED', 'UNKNOWN'))),
    CONSTRAINT ck_deleted_slot_safe CHECK (deleted_at IS NULL OR (physical_state NOT IN ('OCCUPIED','UNKNOWN') AND reservation_state IS NULL))
);
-- DEVIATION (T4-approved): columns required by live FacilityService reads/writes (P1)
CREATE UNIQUE INDEX IF NOT EXISTS uq_active_slot_code_ci ON parking_slots(spatial_unit_id, upper(slot_code)) WHERE deleted_at IS NULL;
-- Non-partial site-wide uniqueness: keeps identifier history reserved (A5 restore/resurrect invariant)
CREATE UNIQUE INDEX IF NOT EXISTS uq_site_slot_code_ci ON parking_slots(tenant_id, site_id, upper(slot_code));
CREATE INDEX IF NOT EXISTS idx_parking_slots_tenant_id ON parking_slots(tenant_id);
CREATE INDEX IF NOT EXISTS idx_parking_slots_site_id ON parking_slots(site_id);
CREATE INDEX IF NOT EXISTS idx_parking_slots_spatial_unit_id ON parking_slots(spatial_unit_id);
CREATE INDEX IF NOT EXISTS idx_parking_slots_physical_state ON parking_slots(physical_state);

-- 5. BẢNG TƯƠNG THÍCH LOẠI XE CHO CHỖ ĐỖ (SLOT COMPATIBILITIES)
CREATE TABLE IF NOT EXISTS slot_compatibilities (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    slot_id UUID NOT NULL REFERENCES parking_slots(id) ON DELETE CASCADE,
    vehicle_type VARCHAR(50) NOT NULL CHECK (vehicle_type IN ('CAR', 'MOTORCYCLE', 'OVERSIZED')),
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE (slot_id, vehicle_type)
);
CREATE INDEX IF NOT EXISTS idx_slot_compatibilities_slot ON slot_compatibilities(slot_id);
CREATE INDEX IF NOT EXISTS idx_slot_compatibilities_type ON slot_compatibilities(vehicle_type);

-- 6. BẢNG LUỒNG ĐI NỘI BỘ (PARKING ACCESS PATHS)
CREATE TABLE IF NOT EXISTS parking_access_paths (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL REFERENCES parking_sites(id) ON DELETE RESTRICT,
    path_code VARCHAR(50) NOT NULL,
    from_unit_id UUID REFERENCES spatial_units(id) ON DELETE RESTRICT,
    to_unit_id UUID REFERENCES spatial_units(id) ON DELETE RESTRICT,
    map_data JSONB,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    deleted_at TIMESTAMPTZ,
    CHECK (from_unit_id IS NULL OR to_unit_id IS NULL OR from_unit_id <> to_unit_id)
);
CREATE UNIQUE INDEX IF NOT EXISTS uq_active_access_path_code ON parking_access_paths(site_id, upper(path_code)) WHERE deleted_at IS NULL;
CREATE INDEX IF NOT EXISTS idx_access_paths_site ON parking_access_paths(site_id);

-- 7. CÁC THAO TÁC CẤU TRÚC (STRUCTURE OPERATIONS)
CREATE TABLE IF NOT EXISTS structure_operations (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    site_id UUID NOT NULL REFERENCES parking_sites(id) ON DELETE RESTRICT,
    tenant_id UUID NOT NULL,
    actor_id UUID NOT NULL,
    idempotency_key UUID NOT NULL,
    request JSONB NOT NULL,
    status TEXT NOT NULL CHECK(status IN ('pending','failed','completed')),
    physical_committed BOOLEAN NOT NULL DEFAULT FALSE,
    impact JSONB,
    reason TEXT,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE(site_id, idempotency_key)
);
CREATE INDEX IF NOT EXISTS idx_structure_operations_site ON structure_operations(site_id);

-- 8. BẢNG KIỂM TOÁN CHỖ ĐỖ (STRUCTURE SLOT AUDIT - ZERO CASCADE)
-- Ràng buộc RESTRICT/SET NULL: Không cho phép CASCADE xóa mất dữ liệu kiểm toán.
CREATE TABLE IF NOT EXISTS structure_slot_audit (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    site_id UUID NOT NULL REFERENCES parking_sites(id) ON DELETE RESTRICT,
    slot_id UUID REFERENCES parking_slots(id) ON DELETE SET NULL,
    actor_id UUID NOT NULL,
    action TEXT NOT NULL,
    reason TEXT NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX IF NOT EXISTS idx_structure_slot_audit_site ON structure_slot_audit(site_id);
CREATE INDEX IF NOT EXISTS idx_structure_slot_audit_slot ON structure_slot_audit(slot_id);

-- 9. BẢNG KIỂM TOÁN THAY ĐỔI CẤU TRÚC (STRUCTURE CHANGE AUDIT - ZERO CASCADE)
CREATE TABLE IF NOT EXISTS structure_change_audit (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    site_id UUID NOT NULL REFERENCES parking_sites(id) ON DELETE RESTRICT,
    actor_id UUID NOT NULL,
    operation_id UUID REFERENCES structure_operations(id) ON DELETE SET NULL,
    before_state JSONB,
    after_state JSONB NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX IF NOT EXISTS ix_structure_change_history ON structure_change_audit(site_id, created_at);

-- 10. BẢNG ĐỒNG BỘ CẤU TRÚC (STRUCTURE SYNCHRONIZATIONS - 2PC PROTOCOL)
CREATE TABLE IF NOT EXISTS structure_synchronizations (
    token UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL REFERENCES parking_sites(id),
    operation_id UUID REFERENCES structure_operations(id),
    state TEXT NOT NULL CHECK (state IN ('preparing','aborting','ready','completed')),
    outcome JSONB,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    CHECK (state <> 'ready' OR outcome IS NOT NULL)
);
CREATE INDEX IF NOT EXISTS ix_structure_synchronizations_pending
    ON structure_synchronizations(created_at) WHERE state <> 'completed';

-- 11. BẢNG CỬA SỔ BẢO TRÌ CẤU TRÚC (STRUCTURE MAINTENANCE WINDOWS - SPARK-238)
-- BEGIN SPARK-238 maintenance schema
CREATE TABLE IF NOT EXISTS structure_maintenance_windows (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL REFERENCES parking_sites(id) ON DELETE CASCADE,
    unit_id UUID NULL REFERENCES spatial_units(id) ON DELETE CASCADE,
    slot_id UUID NULL REFERENCES parking_slots(id) ON DELETE CASCADE,
    service_window TSTZRANGE NOT NULL,
    reason TEXT NOT NULL,
    created_by UUID NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    cancelled_at TIMESTAMPTZ NULL,
    enforcement_state TEXT NOT NULL DEFAULT 'pending'
        CHECK (enforcement_state IN ('pending', 'acknowledged', 'failed')),
    enforcement_ref UUID NULL,
    acknowledged_at TIMESTAMPTZ NULL,
    start_notified_at TIMESTAMPTZ NULL,
    end_notified_at TIMESTAMPTZ NULL,
    revision BIGINT NOT NULL DEFAULT 1,
    CONSTRAINT ck_window_nonempty CHECK (NOT isempty(service_window)),
    CONSTRAINT ck_window_scope CHECK (slot_id IS NULL OR unit_id IS NOT NULL)
);

-- SPARK-238 maintenance-v2 additive
ALTER TABLE structure_maintenance_windows
    ADD COLUMN IF NOT EXISTS start_notified_at TIMESTAMPTZ NULL;
ALTER TABLE structure_maintenance_windows
    ADD COLUMN IF NOT EXISTS end_notified_at TIMESTAMPTZ NULL;
ALTER TABLE structure_maintenance_windows
    ADD COLUMN IF NOT EXISTS revision BIGINT NOT NULL DEFAULT 1;

CREATE INDEX IF NOT EXISTS idx_maintenance_windows_site_time
    ON structure_maintenance_windows USING gist (site_id, service_window);

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'ex_maintenance_windows_site_overlap'
          AND conrelid = 'structure_maintenance_windows'::regclass
    ) THEN
        ALTER TABLE structure_maintenance_windows
            ADD CONSTRAINT ex_maintenance_windows_site_overlap
            EXCLUDE USING gist (site_id WITH =, service_window WITH &&)
            WHERE (cancelled_at IS NULL AND unit_id IS NULL AND slot_id IS NULL);
    END IF;
END
$$;
-- END SPARK-238 maintenance schema

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'ex_maintenance_windows_unit_overlap'
          AND conrelid = 'structure_maintenance_windows'::regclass
    ) THEN
        ALTER TABLE structure_maintenance_windows
            ADD CONSTRAINT ex_maintenance_windows_unit_overlap
            EXCLUDE USING gist (site_id WITH =, unit_id WITH =, service_window WITH &&)
            WHERE (cancelled_at IS NULL AND unit_id IS NOT NULL AND slot_id IS NULL);
    END IF;
END
$$;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'ex_maintenance_windows_slot_overlap'
          AND conrelid = 'structure_maintenance_windows'::regclass
    ) THEN
        ALTER TABLE structure_maintenance_windows
            ADD CONSTRAINT ex_maintenance_windows_slot_overlap
            EXCLUDE USING gist (site_id WITH =, slot_id WITH =, service_window WITH &&)
            WHERE (cancelled_at IS NULL AND slot_id IS NOT NULL);
    END IF;
END
$$;
-- END SPARK-238 maintenance-v2

-- 12. CÁC BẢNG QUẢN LÝ VẬN HÀNH DÀNH CHO OPERATOR
CREATE TABLE IF NOT EXISTS support_tickets (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    user_id UUID NOT NULL,
    subject VARCHAR(255) NOT NULL,
    message TEXT NOT NULL,
    booking_id UUID,
    status VARCHAR(20) NOT NULL DEFAULT 'open'
        CHECK (status IN ('open', 'in-progress', 'resolved')),
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX IF NOT EXISTS idx_support_tickets_site_created
    ON support_tickets (site_id, created_at DESC);

CREATE TABLE IF NOT EXISTS operator_notifications (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    recipient_id UUID NOT NULL,
    notification_type VARCHAR(80) NOT NULL,
    title VARCHAR(255) NOT NULL,
    message TEXT NOT NULL,
    related_entity_id UUID,
    is_read BOOLEAN NOT NULL DEFAULT FALSE,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX IF NOT EXISTS idx_operator_notifications_recipient
    ON operator_notifications (recipient_id, created_at DESC);

CREATE TABLE IF NOT EXISTS operator_audit_logs (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    actor_id UUID,
    actor_role VARCHAR(50) NOT NULL,
    action VARCHAR(100) NOT NULL,
    target_entity VARCHAR(100) NOT NULL,
    target_id UUID,
    reason TEXT NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX IF NOT EXISTS idx_operator_audit_logs_site_created
    ON operator_audit_logs (site_id, created_at DESC);

-- 13. BẢNG CUNG CẤP CẤU HÌNH BÃI CHO QUY TRÌNH TIẾP NHẬN CHỦ BÃI XE (OWNER ONBOARDING)
-- Operations acceptance evidence; resolved tokens are retained to fence delayed messages.
-- HELD has no automatic TTL release: only an acknowledged outcome or fenced abort releases it.

CREATE TABLE IF NOT EXISTS owner_onboarding_provisions (
    application_id uuid PRIMARY KEY,
    site_id uuid NOT NULL UNIQUE REFERENCES parking_sites(id),
    payload jsonb NOT NULL,
    created_at timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 14. PHONG TỎA KHẨN CẤP (OPERATOR EMERGENCY RESTRICTION)
-- Facility owns the immediate physical closure fact; Operations reconciles affected
-- commitments. Vehicles already parked (physical_state = 'OCCUPIED') are never displaced.
-- SPARK-238 emergency-restrictions additive
CREATE TABLE IF NOT EXISTS structure_emergency_restrictions (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL REFERENCES parking_sites(id) ON DELETE CASCADE,
    mode TEXT NOT NULL DEFAULT 'EMERGENCY' CHECK (mode IN ('EMERGENCY', 'FORCED_MAINTENANCE')),
    scope TEXT NOT NULL CHECK (scope IN ('SITE', 'UNIT', 'SLOT')),
    unit_id UUID NULL REFERENCES spatial_units(id) ON DELETE CASCADE,
    slot_id UUID NULL REFERENCES parking_slots(id) ON DELETE CASCADE,
    affected_slot_ids JSONB NOT NULL DEFAULT '[]'::jsonb,
    reason TEXT NOT NULL,
    effective_from TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    effective_until TIMESTAMPTZ NULL,
    created_by UUID NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    released_at TIMESTAMPTZ NULL,
    released_by UUID NULL,
    CONSTRAINT ck_emergency_restriction_scope CHECK (
        (scope = 'SITE' AND unit_id IS NULL AND slot_id IS NULL) OR
        (scope = 'UNIT' AND unit_id IS NOT NULL AND slot_id IS NULL) OR
        (scope = 'SLOT' AND unit_id IS NOT NULL AND slot_id IS NOT NULL)
    ),
    CONSTRAINT ck_emergency_restriction_window CHECK (effective_until IS NULL OR effective_until > effective_from)
);

CREATE INDEX IF NOT EXISTS idx_emergency_restrictions_site_active
    ON structure_emergency_restrictions(site_id, tenant_id)
    WHERE released_at IS NULL;
-- END SPARK-238 emergency-restrictions

-- BEGIN SPARK-244 realtime-projection
BEGIN;
SET LOCAL search_path = public, pg_catalog;
SET LOCAL lock_timeout = '5s';
-- Consumer-side idempotency ledger. Unique on event_id.
CREATE TABLE IF NOT EXISTS processed_events (
    event_id     UUID PRIMARY KEY,
    event_type   TEXT NOT NULL,
    processed_at TIMESTAMPTZ NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_processed_events_event_id
    ON processed_events (event_id);

-- Per-slot sequence watermark — prevents stale/replay regression.
-- Table name matches ReservationDbContext's "slot_sequence_watermarks" mapping.
CREATE TABLE IF NOT EXISTS slot_sequence_watermarks (
    slot_id              UUID PRIMARY KEY,
    last_sequence_number BIGINT NOT NULL,
    updated_at           TIMESTAMPTZ NOT NULL
);

-- Release-once ledger — a session may be released at most once.
CREATE TABLE IF NOT EXISTS occupancy_release_ledger (
    event_id     UUID PRIMARY KEY,
    session_id   UUID NOT NULL,
    slot_id      UUID NOT NULL,
    released_at  TIMESTAMPTZ NOT NULL,
    processed_at TIMESTAMPTZ NOT NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_occupancy_release_session
    ON occupancy_release_ledger (session_id);

COMMIT;
-- END SPARK-244 realtime-projection

-- BEGIN SPARK-244 facility-transactional-outbox
BEGIN;
SET LOCAL search_path = public, pg_catalog;
SET LOCAL lock_timeout = '5s';
SET LOCAL statement_timeout = '30s';

-- 1. Pre-flight check: canonical Facility schema must exist, and any preexisting
--    MassTransit outbox objects must not have incompatible schema shapes.
DO $preflight$
DECLARE
    tbl TEXT;
    expected_col RECORD;
    missing_base TEXT[] := ARRAY[]::TEXT[];
    conflicts TEXT[] := ARRAY[]::TEXT[];
BEGIN
    FOREACH tbl IN ARRAY ARRAY['tenants', 'parking_sites', 'parking_slots']
    LOOP
        IF to_regclass(format('public.%I', tbl)) IS NULL THEN
            missing_base := array_append(missing_base, tbl);
        END IF;
    END LOOP;

    IF cardinality(missing_base) > 0 THEN
        RAISE EXCEPTION USING
            MESSAGE = 'Facility base schema prerequisites are missing; aborting outbox migration.',
            DETAIL = format('Missing tables in public: %s', array_to_string(missing_base, ', '));
    END IF;

    FOR expected_col IN
        SELECT * FROM (VALUES
            ('InboxState', 'Id', 'bigint', true),
            ('InboxState', 'MessageId', 'uuid', true),
            ('InboxState', 'ConsumerId', 'uuid', true),
            ('InboxState', 'LockId', 'uuid', true),
            ('OutboxState', 'OutboxId', 'uuid', true),
            ('OutboxState', 'LockId', 'uuid', true),
            ('OutboxState', 'Created', 'timestamp with time zone', true),
            ('OutboxMessage', 'SequenceNumber', 'bigint', true),
            ('OutboxMessage', 'MessageId', 'uuid', true),
            ('OutboxMessage', 'MessageType', 'text', true),
            ('OutboxMessage', 'Body', 'text', true)
        ) AS cols(table_name, column_name, type_name, required)
    LOOP
        IF to_regclass(format('public.%I', expected_col.table_name)) IS NOT NULL AND NOT EXISTS (
            SELECT 1 FROM pg_attribute a
            JOIN pg_class t ON t.oid = a.attrelid
            JOIN pg_namespace n ON n.oid = t.relnamespace
            WHERE n.nspname = 'public' AND t.relname = expected_col.table_name
              AND t.relkind = 'r' AND a.attname = expected_col.column_name
              AND a.attnum > 0 AND NOT a.attisdropped
              AND format_type(a.atttypid, a.atttypmod) = expected_col.type_name
              AND a.attnotnull = expected_col.required
        ) THEN
            conflicts := array_append(conflicts, format('%I.%I', expected_col.table_name, expected_col.column_name));
        END IF;
    END LOOP;

    IF cardinality(conflicts) > 0 THEN
        RAISE EXCEPTION USING
            MESSAGE = 'Existing outbox tables in Facility DB conflict with MassTransit 8.5.7 model.',
            DETAIL = format('Incompatible columns: %s', array_to_string(conflicts, ', '));
    END IF;
END
$preflight$;

-- 2. Framework-derived MassTransit 8.5.7 EF Core transactional outbox DDL.
CREATE TABLE IF NOT EXISTS "InboxState" (
    "Id" bigint GENERATED BY DEFAULT AS IDENTITY,
    "MessageId" uuid NOT NULL,
    "ConsumerId" uuid NOT NULL,
    "LockId" uuid NOT NULL,
    "RowVersion" bytea,
    "Received" timestamp with time zone NOT NULL,
    "ReceiveCount" integer NOT NULL,
    "ExpirationTime" timestamp with time zone,
    "Consumed" timestamp with time zone,
    "Delivered" timestamp with time zone,
    "LastSequenceNumber" bigint,
    CONSTRAINT "PK_InboxState" PRIMARY KEY ("Id"),
    CONSTRAINT "AK_InboxState_MessageId_ConsumerId" UNIQUE ("MessageId", "ConsumerId")
);

CREATE TABLE IF NOT EXISTS "OutboxState" (
    "OutboxId" uuid NOT NULL,
    "LockId" uuid NOT NULL,
    "RowVersion" bytea,
    "Created" timestamp with time zone NOT NULL,
    "Delivered" timestamp with time zone,
    "LastSequenceNumber" bigint,
    CONSTRAINT "PK_OutboxState" PRIMARY KEY ("OutboxId")
);

CREATE TABLE IF NOT EXISTS "OutboxMessage" (
    "SequenceNumber" bigint GENERATED BY DEFAULT AS IDENTITY,
    "EnqueueTime" timestamp with time zone,
    "SentTime" timestamp with time zone NOT NULL,
    "Headers" text,
    "Properties" text,
    "InboxMessageId" uuid,
    "InboxConsumerId" uuid,
    "OutboxId" uuid,
    "MessageId" uuid NOT NULL,
    "ContentType" character varying(256) NOT NULL,
    "MessageType" text NOT NULL,
    "Body" text NOT NULL,
    "ConversationId" uuid,
    "CorrelationId" uuid,
    "InitiatorId" uuid,
    "RequestId" uuid,
    "SourceAddress" character varying(256),
    "DestinationAddress" character varying(256),
    "ResponseAddress" character varying(256),
    "FaultAddress" character varying(256),
    "ExpirationTime" timestamp with time zone,
    CONSTRAINT "PK_OutboxMessage" PRIMARY KEY ("SequenceNumber"),
    CONSTRAINT "FK_OutboxMessage_InboxState_InboxMessageId_InboxConsumerId" FOREIGN KEY ("InboxMessageId", "InboxConsumerId") REFERENCES "InboxState" ("MessageId", "ConsumerId"),
    CONSTRAINT "FK_OutboxMessage_OutboxState_OutboxId" FOREIGN KEY ("OutboxId") REFERENCES "OutboxState" ("OutboxId")
);

CREATE INDEX IF NOT EXISTS "IX_InboxState_Delivered" ON "InboxState" ("Delivered");

CREATE INDEX IF NOT EXISTS "IX_OutboxMessage_EnqueueTime" ON "OutboxMessage" ("EnqueueTime");

CREATE INDEX IF NOT EXISTS "IX_OutboxMessage_ExpirationTime" ON "OutboxMessage" ("ExpirationTime");

CREATE UNIQUE INDEX IF NOT EXISTS "IX_OutboxMessage_InboxMessageId_InboxConsumerId_SequenceNumber" ON "OutboxMessage" ("InboxMessageId", "InboxConsumerId", "SequenceNumber");

CREATE UNIQUE INDEX IF NOT EXISTS "IX_OutboxMessage_OutboxId_SequenceNumber" ON "OutboxMessage" ("OutboxId", "SequenceNumber");

CREATE INDEX IF NOT EXISTS "IX_OutboxState_Created" ON "OutboxState" ("Created");

-- 3. Post-apply schema verifier: verify every column, constraint, and index matches ParkingDbContext.
DO $verify$
DECLARE
    expected RECORD;
    failures TEXT[] := ARRAY[]::TEXT[];
BEGIN
    FOR expected IN
        SELECT * FROM (VALUES
            ('InboxState', 'Id', 'bigint', true, 'd'),
            ('InboxState', 'MessageId', 'uuid', true, ''),
            ('InboxState', 'ConsumerId', 'uuid', true, ''),
            ('InboxState', 'LockId', 'uuid', true, ''),
            ('InboxState', 'RowVersion', 'bytea', false, ''),
            ('InboxState', 'Received', 'timestamp with time zone', true, ''),
            ('InboxState', 'ReceiveCount', 'integer', true, ''),
            ('InboxState', 'ExpirationTime', 'timestamp with time zone', false, ''),
            ('InboxState', 'Consumed', 'timestamp with time zone', false, ''),
            ('InboxState', 'Delivered', 'timestamp with time zone', false, ''),
            ('InboxState', 'LastSequenceNumber', 'bigint', false, ''),
            ('OutboxState', 'OutboxId', 'uuid', true, ''),
            ('OutboxState', 'LockId', 'uuid', true, ''),
            ('OutboxState', 'RowVersion', 'bytea', false, ''),
            ('OutboxState', 'Created', 'timestamp with time zone', true, ''),
            ('OutboxState', 'Delivered', 'timestamp with time zone', false, ''),
            ('OutboxState', 'LastSequenceNumber', 'bigint', false, ''),
            ('OutboxMessage', 'SequenceNumber', 'bigint', true, 'd'),
            ('OutboxMessage', 'EnqueueTime', 'timestamp with time zone', false, ''),
            ('OutboxMessage', 'SentTime', 'timestamp with time zone', true, ''),
            ('OutboxMessage', 'Headers', 'text', false, ''),
            ('OutboxMessage', 'Properties', 'text', false, ''),
            ('OutboxMessage', 'InboxMessageId', 'uuid', false, ''),
            ('OutboxMessage', 'InboxConsumerId', 'uuid', false, ''),
            ('OutboxMessage', 'OutboxId', 'uuid', false, ''),
            ('OutboxMessage', 'MessageId', 'uuid', true, ''),
            ('OutboxMessage', 'ContentType', 'character varying(256)', true, ''),
            ('OutboxMessage', 'MessageType', 'text', true, ''),
            ('OutboxMessage', 'Body', 'text', true, ''),
            ('OutboxMessage', 'ConversationId', 'uuid', false, ''),
            ('OutboxMessage', 'CorrelationId', 'uuid', false, ''),
            ('OutboxMessage', 'InitiatorId', 'uuid', false, ''),
            ('OutboxMessage', 'RequestId', 'uuid', false, ''),
            ('OutboxMessage', 'SourceAddress', 'character varying(256)', false, ''),
            ('OutboxMessage', 'DestinationAddress', 'character varying(256)', false, ''),
            ('OutboxMessage', 'ResponseAddress', 'character varying(256)', false, ''),
            ('OutboxMessage', 'FaultAddress', 'character varying(256)', false, ''),
            ('OutboxMessage', 'ExpirationTime', 'timestamp with time zone', false, '')
        ) AS cols(table_name, column_name, type_name, required, identity_kind)
    LOOP
        IF NOT EXISTS (
            SELECT 1 FROM pg_attribute a
            JOIN pg_class t ON t.oid = a.attrelid
            JOIN pg_namespace n ON n.oid = t.relnamespace
            WHERE n.nspname = 'public' AND t.relname = expected.table_name
              AND t.relkind = 'r' AND a.attname = expected.column_name
              AND a.attnum > 0 AND NOT a.attisdropped
              AND format_type(a.atttypid, a.atttypmod) = expected.type_name
              AND a.attnotnull = expected.required
              AND a.attidentity::text = expected.identity_kind
        ) THEN
            failures := array_append(failures, format('missing/incompatible column %I.%I', expected.table_name, expected.column_name));
        END IF;
    END LOOP;

    FOR expected IN
        SELECT * FROM (VALUES
            ('InboxState', 'p', ARRAY['Id'], NULL::text, NULL::text[], NULL::text),
            ('InboxState', 'u', ARRAY['MessageId','ConsumerId'], NULL, NULL, NULL),
            ('OutboxState', 'p', ARRAY['OutboxId'], NULL, NULL, NULL),
            ('OutboxMessage', 'p', ARRAY['SequenceNumber'], NULL, NULL, NULL),
            ('OutboxMessage', 'f', ARRAY['InboxMessageId','InboxConsumerId'], 'InboxState', ARRAY['MessageId','ConsumerId'], 'a'),
            ('OutboxMessage', 'f', ARRAY['OutboxId'], 'OutboxState', ARRAY['OutboxId'], 'a')
        ) AS constraints(table_name, kind, columns, principal, principal_columns, delete_action)
    LOOP
        IF NOT EXISTS (
            SELECT 1 FROM pg_constraint c
            WHERE c.conrelid = to_regclass(format('public.%I', expected.table_name))
              AND c.contype::text = expected.kind AND c.convalidated
              AND NOT c.condeferrable
              AND ARRAY(SELECT a.attname::text FROM unnest(c.conkey) WITH ORDINALITY k(num, position)
                        JOIN pg_attribute a ON a.attrelid = c.conrelid AND a.attnum = k.num
                        ORDER BY k.position) = expected.columns
              AND (expected.principal IS NULL OR (
                  c.confrelid = to_regclass('public.' || quote_ident(expected.principal))
                  AND c.confdeltype::text = expected.delete_action AND c.confupdtype = 'a'
                  AND c.confmatchtype = 's'
                  AND ARRAY(SELECT a.attname::text FROM unnest(c.confkey) WITH ORDINALITY k(num, position)
                            JOIN pg_attribute a ON a.attrelid = c.confrelid AND a.attnum = k.num
                            ORDER BY k.position) = expected.principal_columns))
        ) THEN
            failures := array_append(failures, format('missing/incompatible constraint on %I(%s)', expected.table_name, array_to_string(expected.columns, ',')));
        END IF;
    END LOOP;

    FOR expected IN
        SELECT * FROM (VALUES
            ('InboxState', 'IX_InboxState_Delivered', ARRAY['Delivered'], false),
            ('OutboxState', 'IX_OutboxState_Created', ARRAY['Created'], false),
            ('OutboxMessage', 'IX_OutboxMessage_EnqueueTime', ARRAY['EnqueueTime'], false),
            ('OutboxMessage', 'IX_OutboxMessage_ExpirationTime', ARRAY['ExpirationTime'], false),
            ('OutboxMessage', 'IX_OutboxMessage_InboxMessageId_InboxConsumerId_SequenceNumber', ARRAY['InboxMessageId','InboxConsumerId','SequenceNumber'], true),
            ('OutboxMessage', 'IX_OutboxMessage_OutboxId_SequenceNumber', ARRAY['OutboxId','SequenceNumber'], true)
        ) AS indexes(table_name, index_name, columns, unique_required)
    LOOP
        IF NOT EXISTS (
            SELECT 1 FROM pg_index i JOIN pg_class x ON x.oid = i.indexrelid
            JOIN pg_am m ON m.oid = x.relam
            WHERE i.indrelid = to_regclass(format('public.%I', expected.table_name))
              AND x.relname = expected.index_name
              AND i.indisvalid AND i.indisready AND i.indisunique = expected.unique_required
              AND NOT i.indnullsnotdistinct AND i.indpred IS NULL AND i.indexprs IS NULL
              AND i.indnatts = i.indnkeyatts AND m.amname = 'btree'
              AND ARRAY(SELECT a.attname::text FROM unnest(i.indkey) WITH ORDINALITY k(num, position)
                        JOIN pg_attribute a ON a.attrelid = i.indrelid AND a.attnum = k.num
                        ORDER BY k.position) = expected.columns
        ) THEN
            failures := array_append(failures, format('missing/incompatible index %I on %I', expected.index_name, expected.table_name));
        END IF;
    END LOOP;

    IF cardinality(failures) > 0 THEN
        RAISE EXCEPTION USING
            MESSAGE = 'Facility transactional outbox verification failed.',
            DETAIL = array_to_string(failures, E'\n');
    END IF;
END
$verify$;

COMMIT;
-- END SPARK-244 facility-transactional-outbox

-- BEGIN Facility discovery publication
BEGIN;
CREATE TABLE facility_discovery_version (
    singleton boolean PRIMARY KEY CHECK (singleton),
    revision uuid NOT NULL
);
INSERT INTO facility_discovery_version VALUES (true, gen_random_uuid());
CREATE TABLE facility_discovery_publications (
    site_id uuid PRIMARY KEY REFERENCES parking_sites(id) ON DELETE CASCADE,
    tenant_id uuid NOT NULL REFERENCES tenants(id) ON DELETE CASCADE,
    configuration_version uuid NOT NULL DEFAULT gen_random_uuid(),
    lot_type text NOT NULL CHECK (lot_type IN ('outdoor','basement','multi_storey')),
    categories text[] NOT NULL CHECK (cardinality(categories) BETWEEN 1 AND 2 AND categories <@ ARRAY['CAR','MOTORCYCLE']::text[]),
    window_start timestamptz, window_end timestamptz, window_state text,
    published_at timestamptz NOT NULL DEFAULT statement_timestamp(),
    CHECK ((window_start IS NULL AND window_end IS NULL AND window_state IS NULL) OR
           (window_start IS NOT NULL AND window_end IS NOT NULL AND window_end > window_start AND
            window_state IS NOT NULL AND window_state IN ('open','closed')))
);
CREATE FUNCTION facility_discovery_changed() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    UPDATE facility_discovery_version SET revision=gen_random_uuid() WHERE singleton;
    RETURN NULL;
END $$;
CREATE TRIGGER discovery_membership_changed AFTER INSERT OR DELETE OR UPDATE ON facility_discovery_publications
    FOR EACH ROW EXECUTE FUNCTION facility_discovery_changed();
CREATE FUNCTION facility_discovery_forget_site() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    DELETE FROM facility_discovery_publications WHERE site_id=OLD.id;
    RETURN NULL;
END $$;
CREATE TRIGGER discovery_public_site_edited AFTER UPDATE OF tenant_id,name,address,latitude,longitude,status,deleted_at ON parking_sites
    FOR EACH ROW WHEN ((OLD.tenant_id,OLD.name,OLD.address,OLD.latitude,OLD.longitude,OLD.status,OLD.deleted_at)
        IS DISTINCT FROM (NEW.tenant_id,NEW.name,NEW.address,NEW.latitude,NEW.longitude,NEW.status,NEW.deleted_at))
    EXECUTE FUNCTION facility_discovery_forget_site();
CREATE FUNCTION facility_discovery_forget_tenant() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    DELETE FROM facility_discovery_publications WHERE tenant_id=OLD.id;
    RETURN NULL;
END $$;
CREATE TRIGGER discovery_tenant_changed AFTER UPDATE OF status,deleted_at ON tenants
    FOR EACH ROW WHEN ((OLD.status, OLD.deleted_at) IS DISTINCT FROM (NEW.status, NEW.deleted_at))
    EXECUTE FUNCTION facility_discovery_forget_tenant();
COMMIT;
-- END Facility discovery publication
