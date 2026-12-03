-- ======================================================================================
-- MICROSERVICE: IOT & RECOGNITION SERVICE DATABASE (IoTDb)
-- Domain: Edge Devices, Barrier Gates, Raw Telemetries, LPR Evidence & Recognition,
--         AI Assistant Module (Conversations, Messages, Tool Runs)
-- Message Broker: RabbitMQ + MassTransit (Inter-service) & MQTT (IoT Devices)
-- Architectural Standard: Clean Architecture / DDD v1.0 RC3
-- ======================================================================================
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";

-- 1. BẢNG DANH SÁCH THIẾT BỊ NGOẠI VI (DEVICES)
CREATE TABLE devices (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    device_code VARCHAR(100) NOT NULL,
    device_type VARCHAR(50) NOT NULL CHECK (device_type IN ('CAMERA_LPR', 'SENSOR', 'BARRIER_GATE')),
    location_desc VARCHAR(255),
    ip_address VARCHAR(45),
    mac_address VARCHAR(45),
    status VARCHAR(50) NOT NULL DEFAULT 'UNKNOWN' CHECK (status IN ('UNKNOWN', 'ONLINE', 'OFFLINE', 'MAINTENANCE')),
    last_ping_at TIMESTAMPTZ,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE (tenant_id, site_id, device_code)
);
CREATE INDEX idx_devices_site ON devices(site_id, status);

-- 2. BẢNG SỰ KIỆN NHẬN DIỆN BIỂN SỐ (LPR RECOGNITION EVENTS & EVIDENCE)
-- Ràng buộc SET NULL: Xóa thiết bị camera KHÔNG làm mất dữ liệu chứng cứ LPR.
-- Hỗ trợ upload ảnh thủ công (device_id NULL) và kết quả nhận diện không chắc chắn.
CREATE TABLE lpr_events (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    device_id UUID NULL REFERENCES devices(id) ON DELETE SET NULL,
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    
    -- Dữ liệu nhận diện biển số & Trạng thái không chắc chắn
    original_plate VARCHAR(50) NULL,
    normalized_plate VARCHAR(50) NULL,
    confidence_score DECIMAL(5,2) CHECK (confidence_score >= 0 AND confidence_score <= 100),
    recognition_outcome VARCHAR(50) NOT NULL DEFAULT 'SUCCESS' 
        CHECK (recognition_outcome IN ('SUCCESS', 'UNREADABLE', 'MULTIPLE_CANDIDATES', 'TIMEOUT', 'NO_PLATE', 'MANUAL_REVIEW')),
    model_version VARCHAR(50),
    
    -- Chứng cứ Media theo contract v1.0
    image_url VARCHAR(500),
    media_asset_id UUID NULL,
    media_retention_class VARCHAR(50) NOT NULL DEFAULT 'STANDARD_30_DAYS',
    
    -- Hiệu chỉnh thủ công của Operator
    corrected_plate VARCHAR(50) NULL,
    corrected_by UUID NULL,
    corrected_at TIMESTAMPTZ NULL,
    
    direction VARCHAR(50) NOT NULL CHECK (direction IN ('INBOUND', 'OUTBOUND')),
    processed_status VARCHAR(50) NOT NULL DEFAULT 'UNPROCESSED' CHECK (processed_status IN ('UNPROCESSED', 'SYNCED_TO_OPERATIONS')),
    captured_at TIMESTAMPTZ NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX idx_lpr_events_site_time ON lpr_events(site_id, captured_at DESC);
CREATE INDEX idx_lpr_events_plate ON lpr_events(normalized_plate);
CREATE INDEX idx_lpr_events_outcome ON lpr_events(recognition_outcome);

-- 3. BẢNG TELEMETRY CẢM BIẾN CHỖ ĐỖ (SENSOR TELEMETRIES)
CREATE TABLE sensor_telemetries (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    device_id UUID NULL REFERENCES devices(id) ON DELETE SET NULL,
    tenant_id UUID NOT NULL,
    site_id UUID NOT NULL,
    slot_id UUID NOT NULL, -- Logical ID trỏ sang FacilityDb
    is_occupied BOOLEAN NOT NULL,
    detected_at TIMESTAMPTZ NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX idx_sensor_telemetries_site_slot ON sensor_telemetries(site_id, slot_id, detected_at DESC);

-- BEGIN canonical Assistant schema
-- Fresh database only. Existing Assistant data uses reviewed migrations; never infer Account ownership.
-- 4. BẢNG HỘI THOẠI TRỢ LÝ ẢO AI (ASSISTANT CONVERSATIONS)
-- Module AI Assistant thuộc quyền quản lý của IoT & Recognition Service theo kiến trúc v1.0
CREATE TABLE assistant_conversations (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    user_id UUID NOT NULL, -- Logical ID trỏ sang UserDb
    session_token VARCHAR(255),
    title VARCHAR(255) NOT NULL DEFAULT 'New Conversation',
    context_scope JSONB, -- Lưu trữ ngữ cảnh bãi xe, xe hiện tại đang hỏi
    owner_account_id UUID NOT NULL,
    client_conversation_id UUID NOT NULL,
    locale VARCHAR(2) NOT NULL,
    revision BIGINT NOT NULL DEFAULT 0,
    last_message_at TIMESTAMPTZ,
    expires_at TIMESTAMPTZ,
    retention_hold BOOLEAN NOT NULL DEFAULT false,
    chat_role VARCHAR(8) CHECK (chat_role IN ('driver','admin','owner')),
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    deleted_at TIMESTAMPTZ NULL
);
CREATE INDEX idx_assistant_conversations_user ON assistant_conversations(user_id, updated_at DESC);
CREATE UNIQUE INDEX ux_assistant_conversation_client ON assistant_conversations(owner_account_id,chat_role,client_conversation_id);
-- Final history state matches the reviewed 20261201 Assistant history upgrade.
CREATE INDEX ix_assistant_conversation_history
    ON assistant_conversations(owner_account_id,chat_role,(COALESCE(last_message_at,created_at)) DESC,id DESC)
    WHERE chat_role IS NOT NULL;
CREATE INDEX ix_assistant_conversation_activity ON assistant_conversations(owner_account_id,(COALESCE(last_message_at,created_at)) DESC,id DESC);
CREATE INDEX ix_assistant_conversation_expiry ON assistant_conversations(expires_at) WHERE NOT retention_hold;

-- 5. BẢNG TIN NHẮN TRỢ LÝ ẢO AI (ASSISTANT MESSAGES)
CREATE TABLE assistant_messages (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    conversation_id UUID NOT NULL REFERENCES assistant_conversations(id) ON DELETE CASCADE,
    sender_role VARCHAR(50) NOT NULL CHECK (sender_role IN ('USER', 'ASSISTANT', 'SYSTEM', 'TOOL')),
    content TEXT NOT NULL,
    tool_call_id VARCHAR(100) NULL,
    tokens_count INT NULL,
    sequence BIGINT NOT NULL,
    client_message_id UUID NOT NULL,
    response JSONB NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX idx_assistant_messages_conversation ON assistant_messages(conversation_id, created_at);
CREATE UNIQUE INDEX ux_assistant_message_sequence ON assistant_messages(conversation_id,sequence);

-- 6. BẢNG NHẬT KÝ THỰC THI TOOL CALL CỦA AI (ASSISTANT TOOL RUNS)
CREATE TABLE assistant_tool_runs (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    conversation_id UUID NOT NULL REFERENCES assistant_conversations(id) ON DELETE CASCADE,
    message_id UUID NULL REFERENCES assistant_messages(id) ON DELETE SET NULL,
    tool_name VARCHAR(100) NOT NULL,
    input_parameters JSONB NOT NULL,
    output_result JSONB,
    status VARCHAR(50) NOT NULL DEFAULT 'PENDING' CHECK (status IN ('PENDING', 'SUCCESS', 'FAILED')),
    executed_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX idx_assistant_tool_runs_conv ON assistant_tool_runs(conversation_id, executed_at);

CREATE TABLE IF NOT EXISTS assistant_requests (
 id uuid PRIMARY KEY, conversation_id uuid NOT NULL REFERENCES assistant_conversations(id) ON DELETE CASCADE,
 owner_account_id uuid NOT NULL, client_message_id uuid NOT NULL, fingerprint varchar(64) NOT NULL,
 state varchar(16) NOT NULL CHECK(state IN ('running','completed','failed','cancelled')),
 deadline timestamptz NOT NULL, created_at timestamptz NOT NULL, finished_at timestamptz,
 user_message_id uuid NOT NULL REFERENCES assistant_messages(id) ON DELETE CASCADE,
 answer jsonb, error_code varchar(64), snapshot jsonb NOT NULL,
 UNIQUE(owner_account_id,conversation_id,client_message_id), UNIQUE(conversation_id,client_message_id),
 CHECK ((state='running' AND finished_at IS NULL AND answer IS NULL AND error_code IS NULL)
 OR (state='completed' AND finished_at IS NOT NULL AND answer IS NOT NULL AND error_code IS NULL)
 OR (state='failed' AND finished_at IS NOT NULL AND answer IS NULL AND error_code IS NOT NULL)
 OR (state='cancelled' AND finished_at IS NOT NULL AND answer IS NULL AND error_code IS NULL))
);
CREATE UNIQUE INDEX IF NOT EXISTS ux_assistant_request_running ON assistant_requests(conversation_id) WHERE state='running';
CREATE INDEX IF NOT EXISTS ix_assistant_request_deadline ON assistant_requests(deadline) WHERE state='running';

CREATE TABLE IF NOT EXISTS assistant_management_state (id integer PRIMARY KEY CHECK(id=1),state jsonb NOT NULL);
CREATE TABLE IF NOT EXISTS assistant_management_credentials (slot_id uuid NOT NULL,version uuid PRIMARY KEY,protected_value text NOT NULL);
CREATE TABLE IF NOT EXISTS assistant_management_receipts (actor uuid NOT NULL,mutation_id uuid NOT NULL,fingerprint text NOT NULL,revision bigint UNIQUE NOT NULL,action text NOT NULL,at timestamptz NOT NULL,PRIMARY KEY(actor,mutation_id));
INSERT INTO assistant_management_state(id,state) VALUES(1,'{"Revision":0,"Enabled":false,"MaintenanceMessage":"Trợ lý đang bảo trì. Vui lòng thử lại sau.","Providers":[{"Id":"gemini","Model":"gemini-3.8-flash","Enabled":false,"Priority":1},{"Id":"openai","Model":"gpt-5.4-mini-2026-03-17","Enabled":false,"Priority":2}],"Keys":[]}') ON CONFLICT(id) DO NOTHING;

CREATE TABLE IF NOT EXISTS assistant_connection_tests (
  actor uuid NOT NULL, request_id uuid NOT NULL, configuration_id uuid NOT NULL,
  revision bigint NOT NULL, model text NOT NULL, admitted_at timestamptz NOT NULL,
  result jsonb NULL, PRIMARY KEY(actor,request_id)
);
CREATE INDEX IF NOT EXISTS ix_assistant_connection_tests_rate ON assistant_connection_tests(actor,configuration_id,admitted_at);
CREATE INDEX IF NOT EXISTS ix_assistant_connection_tests_expiry ON assistant_connection_tests(admitted_at);
-- END canonical Assistant schema
