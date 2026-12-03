CREATE TABLE IF NOT EXISTS reported_issues (
    id UUID PRIMARY KEY,
    requester_id UUID NOT NULL,
    site_id UUID NOT NULL,
    reporter_name VARCHAR(255) NOT NULL,
    reporter_phone VARCHAR(32) NOT NULL,
    issue_type VARCHAR(32) NOT NULL CHECK (issue_type IN ('LOST_VEHICLE_CARD', 'COMPLAINT', 'OTHER')),
    description TEXT NOT NULL,
    status VARCHAR(20) NOT NULL DEFAULT 'OPEN' CHECK (status IN ('OPEN', 'RESOLVED')),
    resolved_by_id UUID NULL,
    resolved_by_name VARCHAR(255) NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    resolved_at TIMESTAMPTZ NULL,
    deleted_at TIMESTAMPTZ NULL,
    CHECK (
        (status = 'OPEN' AND resolved_by_id IS NULL AND resolved_by_name IS NULL AND resolved_at IS NULL)
        OR
        (status = 'RESOLVED' AND resolved_by_id IS NOT NULL AND resolved_by_name IS NOT NULL AND resolved_at IS NOT NULL)
    )
);

CREATE INDEX IF NOT EXISTS idx_reported_issues_requester_history
    ON reported_issues(requester_id, created_at DESC) WHERE deleted_at IS NULL;
CREATE INDEX IF NOT EXISTS idx_reported_issues_site_status_created
    ON reported_issues(site_id, status, created_at DESC);
