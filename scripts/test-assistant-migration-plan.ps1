# Offline artifact verification; no environment file or DB is needed.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
function docker { throw 'Unexpected Docker call.' }
function dotnet { throw 'Unexpected dotnet call.' }
$runner = Join-Path $PSScriptRoot 'apply-workflow-migrations.ps1'
$iot = @(& $runner -Service Iot -SchemaRoot $root -PlanAssistant)
$facility = @(& $runner -Service Parking -SchemaRoot $root -PlanAssistant)
if ($iot.Count -ne 5 -or $facility.Count -ne 1) { throw 'Migration count differs.' }
if ($iot[0].File -notlike '*20261103_iot_assistant_management.sql' -or
    $iot[1].File -notlike '*20261105_iot_assistant_s02.sql' -or
    $iot[2].File -notlike '*20261105_iot_assistant_s05.sql' -or
    $iot[3].File -notlike '*20261110_iot_assistant_current_chat.sql' -or
    $iot[4].File -notlike '*20261201_iot_assistant_history.sql') { throw 'Dependency order differs.' }
$compose = Get-Content -LiteralPath (Join-Path $root 'compose.schema-integration.yml') -Raw
$mounts = [regex]::Matches($compose, '(?m)^\s+- \./(scripts/database/migrations/[^:\s]+_iot_assistant_[^:\s]+\.sql):/docker-entrypoint-initdb.d/([0-9]+)-[^:\s]+:ro\s*$')
if ($mounts.Count -ne 0) { throw 'Fresh IoT initialization must use the consolidated canonical base, not legacy overlays.' }
$canonical = Get-Content -LiteralPath (Join-Path $root 'scripts/database/microservices/06-iot-recognition-service-db.sql') -Raw -Encoding UTF8
foreach ($token in @('assistant_management_state','assistant_management_credentials','assistant_management_receipts',
    'assistant_connection_tests','assistant_requests','owner_account_id UUID NOT NULL','chat_role VARCHAR(8)',
    'ix_assistant_conversation_history','ux_assistant_conversation_client','ux_assistant_message_sequence')) {
    if (!$canonical.Contains($token)) { throw "Canonical Assistant schema missing $token." }
}
if ($canonical -match 'CREATE\s+UNIQUE\s+INDEX\s+(?:IF\s+NOT\s+EXISTS\s+)?ux_assistant_conversation_current\b') {
    throw 'Fresh Assistant history schema must not impose the retired single-current-chat index.'
}
foreach ($row in @($iot) + @($facility)) {
    if ($row.State -ne 'UNVERIFIED' -or $row.Sha256 -cne (Get-FileHash -LiteralPath (Join-Path $root $row.File) -Algorithm SHA256).Hash) {
        throw 'Invalid approval artifact.'
    }
}
if (@($iot | Where-Object { $_.Database -ne 'smartpark_iot' }).Count -or $facility[0].Database -ne 'smartpark_facility') { throw 'Wrong DB mapping.' }
$rejected = $false
try { & $runner -Service User -SchemaRoot $root -PlanAssistant }
catch { $rejected = $_.Exception.Message -match 'supports only' }
if (!$rejected) { throw 'Unsupported service accepted.' }
Write-Host 'PASS: ordered SQL approval artifacts, DB targets, exact SHA256, UNVERIFIED state, unsupported-service guard; no DB/CLI.'
