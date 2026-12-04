# Runs only against a fresh PostgreSQL container, with an automatically allocated loopback port.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$nonce = [Guid]::NewGuid().ToString('N')
$database = "assistant_test_$nonce"
$image = 'postgres:16-alpine'
$oldPassword = $env:POSTGRES_PASSWORD
$oldPort = $env:SMARTPARK_TEST_ASSISTANT_PORT
$oldNonce = $env:SMARTPARK_TEST_ASSISTANT_NONCE
$oldTestPassword = $env:SMARTPARK_TEST_ASSISTANT_PASSWORD
$container = $null
$baseSchema = 'scripts/database/microservices/06-iot-recognition-service-db.sql'
$assistantMigrations = @(
    'scripts/database/migrations/20261103_iot_assistant_management.sql'
    'scripts/database/migrations/20261105_iot_assistant_s02.sql'
    'scripts/database/migrations/20261105_iot_assistant_s05.sql',
    'scripts/database/migrations/20261110_iot_assistant_current_chat.sql'
    'scripts/database/migrations/20261201_iot_assistant_history.sql'
)

function Invoke-TestSchema([string[]]$SqlFiles, [string]$DatabaseName = $database) {
    $OutputEncoding = [System.Text.UTF8Encoding]::new($false)
    foreach ($relativePath in $SqlFiles) {
        Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $root $relativePath) |
            docker exec -i $container psql -X -q -v ON_ERROR_STOP=1 -U postgres -d $DatabaseName
        if ($LASTEXITCODE -ne 0) { throw "Disposable database setup failed at $relativePath." }
    }
}

function Get-AssistantDataFingerprint([string]$DatabaseName) {
    $sql = @'
SELECT md5(string_agg(payload, E'\n' ORDER BY payload COLLATE "C")) FROM (
    SELECT 'settings:' || to_jsonb(row_data)::text AS payload FROM assistant_management_state row_data
    UNION ALL SELECT 'credential:' || to_jsonb(row_data)::text FROM assistant_management_credentials row_data
    UNION ALL SELECT 'mutation:' || to_jsonb(row_data)::text FROM assistant_management_receipts row_data
    UNION ALL SELECT 'diagnostic:' || to_jsonb(row_data)::text FROM assistant_connection_tests row_data
    UNION ALL SELECT 'conversation:' || to_jsonb(row_data)::text FROM assistant_conversations row_data
    UNION ALL SELECT 'message:' || to_jsonb(row_data)::text FROM assistant_messages row_data
    UNION ALL SELECT 'request:' || to_jsonb(row_data)::text FROM assistant_requests row_data
    UNION ALL SELECT 'tool:' || to_jsonb(row_data)::text FROM assistant_tool_runs row_data
) fingerprint;
'@
    # Piping the SQL preserves quoted PostgreSQL identifiers under Windows PowerShell 5.1.
    $fingerprint = $sql | docker exec -i $container psql -X -A -t -q -v ON_ERROR_STOP=1 -U postgres -d $DatabaseName
    if ($LASTEXITCODE -ne 0 -or $fingerprint -notmatch '^[a-f0-9]{32}$') { throw 'Could not verify disposable Assistant rows.' }
    return $fingerprint
}

try {
    $env:POSTGRES_PASSWORD = [Guid]::NewGuid().ToString('N')
    $container = docker run --rm --detach --pull never --name $database --publish '127.0.0.1::5432' `
        --env POSTGRES_PASSWORD --env "POSTGRES_DB=$database" $image
    if ($LASTEXITCODE -ne 0 -or $container -notmatch '^[a-f0-9]{64}$') {
        throw "Failed to start the disposable PostgreSQL container. The $image image must be available locally."
    }
    $ready = $false
    for ($attempt = 0; $attempt -lt 30; $attempt++) {
        docker exec $container pg_isready -h 127.0.0.1 -U postgres -d $database | Out-Null
        if ($LASTEXITCODE -eq 0) { $ready = $true; break }
        Start-Sleep -Seconds 1
    }
    if (!$ready) { throw 'Disposable PostgreSQL did not start within the test timeout.' }

    # Prove the fresh canonical schema independently of historical migration replay.
    $freshDatabase = "assistant_canonical_$nonce"
    docker exec $container createdb -U postgres $freshDatabase
    if ($LASTEXITCODE -ne 0) { throw 'Could not create disposable canonical-schema database.' }
    Invoke-TestSchema @($baseSchema) $freshDatabase
    $freshCheck = @'
SELECT to_regclass('public.assistant_management_state') IS NOT NULL
    AND to_regclass('public.assistant_connection_tests') IS NOT NULL
    AND to_regclass('public.assistant_requests') IS NOT NULL
    AND to_regclass('public.ix_assistant_conversation_history') IS NOT NULL
    AND to_regclass('public.ux_assistant_conversation_current') IS NULL
    AND to_regclass('public.ux_assistant_conversation_client') IS NOT NULL
    AND EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema='public'
        AND table_name='assistant_conversations' AND column_name='chat_role')
    AND (SELECT count(*)=1 FROM assistant_management_state);
'@
    $freshReady = $freshCheck | docker exec -i $container psql -X -qAt -v ON_ERROR_STOP=1 -U postgres -d $freshDatabase
    if ($LASTEXITCODE -ne 0 -or $freshReady -cne 't') { throw 'Fresh canonical Assistant schema is incomplete.' }
    Write-Host 'PASS: fresh canonical Assistant schema includes management, S02, S05 and conversation history without overlays.'

    $canonical = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $root $baseSchema)
    $assistantStart = $canonical.IndexOf('-- BEGIN canonical Assistant schema', [StringComparison]::Ordinal)
    if ($assistantStart -lt 0) { throw 'Canonical Assistant boundary missing.' }
    $canonical.Substring(0, $assistantStart) |
        docker exec -i $container psql -X -q -v ON_ERROR_STOP=1 -U postgres -d $database
    if ($LASTEXITCODE -ne 0) { throw 'Could not create the isolated pre-Assistant base.' }
    # Historical migrations construct S05, then the current-chat migration upgrades real legacy rows.
    Invoke-TestSchema $assistantMigrations[0..2]
    # Tool-run DDL is unchanged by the conversation migrations and must exist for dump/restore checks.
    $toolRunsStart = $canonical.IndexOf('CREATE TABLE assistant_tool_runs (', [StringComparison]::Ordinal)
    $toolRunsEnd = $canonical.IndexOf('CREATE TABLE IF NOT EXISTS assistant_requests (', [StringComparison]::Ordinal)
    if ($toolRunsStart -lt 0 -or $toolRunsEnd -le $toolRunsStart) { throw 'Canonical tool-run boundary missing.' }
    $canonical.Substring($toolRunsStart, $toolRunsEnd - $toolRunsStart) |
        docker exec -i $container psql -X -q -v ON_ERROR_STOP=1 -U postgres -d $database
    if ($LASTEXITCODE -ne 0) { throw 'Could not create isolated legacy tool-run schema.' }
    $legacy = @'
INSERT INTO assistant_conversations
    (id,user_id,owner_account_id,client_conversation_id,title,locale,created_at,updated_at,last_message_at,expires_at,retention_hold)
SELECT id::uuid,'10000000-0000-4000-8000-000000000011','10000000-0000-4000-8000-000000000012',id::uuid,
    title,'vi',statement_timestamp()-interval '10 days',statement_timestamp(),
    statement_timestamp()-age,expires_at,held
FROM (VALUES
    ('10000000-0000-4000-8000-000000000001','Latest eligible',interval '1 day','2099-01-01 UTC'::timestamptz,false),
    ('10000000-0000-4000-8000-000000000002','Older eligible',interval '2 days','2099-01-02 UTC'::timestamptz,false),
    ('10000000-0000-4000-8000-000000000003','Expired held',interval '1 hour','2000-01-01 UTC'::timestamptz,true)
) AS fixture(id,title,age,expires_at,held);
INSERT INTO assistant_messages (id,conversation_id,sender_role,content,created_at,sequence,client_message_id,response)
VALUES ('10000000-0000-4000-8000-000000000004','10000000-0000-4000-8000-000000000002','USER',
    'Legacy fixture',statement_timestamp(),1,'10000000-0000-4000-8000-000000000005','{}');
'@
    $legacy | docker exec -i $container psql -X -q -v ON_ERROR_STOP=1 -U postgres -d $database
    if ($LASTEXITCODE -ne 0) { throw 'Could not seed the disposable S05 upgrade fixture.' }
    Invoke-TestSchema @($assistantMigrations[3])
    $upgradeCheck = @'
SELECT
    (SELECT chat_role='driver' AND expires_at IS NULL FROM assistant_conversations WHERE title='Latest eligible')
    AND (SELECT chat_role IS NULL AND expires_at='2099-01-02 UTC' FROM assistant_conversations WHERE title='Older eligible')
    AND (SELECT chat_role IS NULL AND retention_hold AND expires_at='2000-01-01 UTC' FROM assistant_conversations WHERE title='Expired held')
    AND EXISTS (SELECT 1 FROM assistant_messages WHERE content='Legacy fixture');
'@
    $upgraded = $upgradeCheck | docker exec -i $container psql -X -qAt -v ON_ERROR_STOP=1 -U postgres -d $database
    if ($LASTEXITCODE -ne 0 -or $upgraded -cne 't') { throw 'The current-chat migration did not preserve the expected S05 data.' }
    Write-Host 'PASS: populated S05 upgrade keeps the latest eligible chat, legacy deadlines, hold and message.'

    # History changes only indexes: keep the current-chat upgrade assertions above
    # separate, then prove all existing rows survive the history transition.
    $beforeHistory = Get-AssistantDataFingerprint $database
    Invoke-TestSchema @($assistantMigrations[4])
    if ((Get-AssistantDataFingerprint $database) -ne $beforeHistory) {
        throw 'The history migration modified existing Assistant rows.'
    }
    $historyCheck = @'
SELECT to_regclass('public.ix_assistant_conversation_history') IS NOT NULL
    AND to_regclass('public.ux_assistant_conversation_current') IS NULL
    AND to_regclass('public.ux_assistant_conversation_client') IS NOT NULL;
'@
    $historyReady = $historyCheck | docker exec -i $container psql -X -qAt -v ON_ERROR_STOP=1 -U postgres -d $database
    if ($LASTEXITCODE -ne 0 -or $historyReady -cne 't') { throw 'The history migration did not establish the reviewed indexes.' }
    Write-Host 'PASS: history migration preserves every existing Assistant row and replaces only the single-current index.'

    $mapping = @(docker port $container '5432/tcp')
    if ($LASTEXITCODE -ne 0 -or $mapping.Count -ne 1 -or $mapping[0] -notmatch '^127\.0\.0\.1:(\d+)$') {
        throw 'Expected one loopback PostgreSQL port.'
    }
    $env:SMARTPARK_TEST_ASSISTANT_PORT = $Matches[1]
    $env:SMARTPARK_TEST_ASSISTANT_NONCE = $nonce
    $env:SMARTPARK_TEST_ASSISTANT_PASSWORD = $env:POSTGRES_PASSWORD
    $project = Join-Path $root 'tests/Services/SmartParking.IoTService.Tests/SmartParking.IoTService.Tests.csproj'
    dotnet test $project -c Release --nologo --no-restore --filter 'FullyQualifiedName~AssistantPostgres'
    if ($LASTEXITCODE -ne 0) { throw 'Assistant PostgreSQL integration tests failed.' }

    $before = Get-AssistantDataFingerprint $database
    $restoreDatabase = "assistant_restore_$nonce"
    $dump = '/tmp/assistant-test.dump'
    docker exec $container pg_dump -Fc -U postgres -d $database -f $dump
    if ($LASTEXITCODE -ne 0) { throw 'Backup of the disposable PostgreSQL fixture failed.' }
    Invoke-TestSchema @($assistantMigrations[4])
    if ((Get-AssistantDataFingerprint $database) -ne $before) {
        throw 'Reapplying Assistant migrations modified the test Settings or conversation data.'
    }
    docker exec $container createdb -U postgres $restoreDatabase
    if ($LASTEXITCODE -ne 0) { throw 'Could not create the disposable restore database.' }
    docker exec $container pg_restore --exit-on-error -U postgres -d $restoreDatabase $dump
    if ($LASTEXITCODE -ne 0 -or (Get-AssistantDataFingerprint $restoreDatabase) -ne $before) {
        throw 'Restored Assistant data did not match the backup.'
    }
    Write-Host 'PASS: Assistant migration replay preserved data and the backup restored into a separate disposable database.'
} finally {
    $env:POSTGRES_PASSWORD = $oldPassword
    $env:SMARTPARK_TEST_ASSISTANT_PORT = $oldPort
    $env:SMARTPARK_TEST_ASSISTANT_NONCE = $oldNonce
    $env:SMARTPARK_TEST_ASSISTANT_PASSWORD = $oldTestPassword
    if ($container -match '^[a-f0-9]{64}$') {
        docker stop $container | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Could not stop the disposable test container $database." }
    }
}
