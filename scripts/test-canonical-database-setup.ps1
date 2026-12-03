# Offline runner regression: all Docker/DB calls are intercepted; no real env file is read.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$runner = Join-Path $PSScriptRoot 'apply-workflow-migrations.ps1'
. (Join-Path $PSScriptRoot 'jwt-environment.ps1')
$originalSigningEnvironment = Get-JwtSigningEnvironment
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('smartpark-canonical-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $scratch
$testEnv = Join-Path $scratch 'fixture.env'
[IO.File]::WriteAllText($testEnv, '# Offline fixture; no credentials')
$global:CanonicalSetupTest_calls = New-Object 'System.Collections.Generic.List[object]'
$global:CanonicalSetupTest_probeState = 'current'
$global:CanonicalSetupTest_failOutbox = $false
$global:CanonicalSetupTest_missingRelation = $false

function Assert-True([bool]$Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
}
function Read-Sql([string]$Path) {
    return Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $root $Path)
}
function docker {
    $sql = @($input) -join "`n"
    $argv = @($args)
    # Only the runner's exec/psql calls are permitted, never up/down/reset/start.
    if ('exec' -notin $argv -or 'psql' -notin $argv) { throw 'Unexpected Docker operation.' }
    $c = [Array]::IndexOf($argv, '-c')
    if ($c -ge 0) { $sql = [string]$argv[$c + 1] }
    $global:CanonicalSetupTest_calls.Add([pscustomobject]@{ Sql = $sql; Arguments = $argv })
    $global:LASTEXITCODE = 0
    if ($sql.Contains('SELECT CASE WHEN EXISTS')) { return $global:CanonicalSetupTest_probeState }
    if ($global:CanonicalSetupTest_failOutbox -and $sql.Contains('-- BEGIN SPARK-244 facility-transactional-outbox')) {
        $global:LASTEXITCODE = 1
        return
    }
    if ($sql.StartsWith('SELECT')) {
        if ($global:CanonicalSetupTest_missingRelation -and $sql.Contains('public."InboxState"')) { return 'f' }
        return 't'
    }
}

try {
    $compose = Read-Sql 'compose.schema-integration.yml'
    $mounts = [regex]::Matches($compose, '(?m)^\s+- \./(scripts/database/[^:\s]+\.sql):/docker-entrypoint-initdb.d/[^\s]+')
    Assert-True ($mounts.Count -eq 7) 'Six databases must load exactly seven canonical base files.'
    foreach ($mount in $mounts) {
        Assert-True ($mount.Groups[1].Value.StartsWith('scripts/database/microservices/')) 'Noncanonical init mount found.'
    }
    $facility = Read-Sql 'scripts/database/microservices/02-facility-service-db.sql'
    $operation = Read-Sql 'scripts/database/microservices/03b-reservation-operations-service-db.sql'
    $iot = Read-Sql 'scripts/database/microservices/06-iot-recognition-service-db.sql'
    # Preserve the reviewed framework-derived preflight, DDL, constraints, indexes and post-verifier byte-for-byte.
    $legacyOutbox = Read-Sql 'scripts/database/integration/facility-transactional-outbox.sql'
    Assert-True ($facility.Contains($legacyOutbox.Substring($legacyOutbox.IndexOf('BEGIN;')).Trim())) 'Canonical Facility outbox differs from the reviewed migration.'
    foreach ($pair in @(
        @($facility, 'scripts/database/integration/realtime-projection.sql'),
        @($operation, 'scripts/database/integration/realtime-outbox.sql')
    )) {
        $overlay = Read-Sql $pair[1]
        Assert-True ($pair[0].Contains($overlay.Substring($overlay.IndexOf('CREATE TABLE')).Trim())) 'Realtime DDL differs from the legacy upgrade source.'
    }
    $discovery = Read-Sql 'scripts/database/migrations/20261106_facility_discovery_publication.sql'
    Assert-True ($facility.Contains($discovery.Substring($discovery.IndexOf('BEGIN;'), $discovery.IndexOf('-- Rollback:') - $discovery.IndexOf('BEGIN;')).Trim())) 'Discovery DDL/trigger behavior differs.'

    foreach ($state in @('empty','current')) {
        $global:CanonicalSetupTest_probeState = $state
        foreach ($service in @('User','Parking','Operation','Payment','Notification','Iot')) {
            $global:CanonicalSetupTest_calls.Clear()
            $null = & $runner -Service $service -SchemaRoot $root -EnvPath $testEnv
            $sql = ($global:CanonicalSetupTest_calls.Sql -join "`n")
            $base = switch ($service) {
                'User' { Read-Sql 'scripts/database/microservices/01-user-access-service-db.sql' }
                'Parking' { $facility }
                'Operation' { $operation }
                'Payment' { Read-Sql 'scripts/database/microservices/04-payment-pricing-service-db.sql' }
                'Notification' { Read-Sql 'scripts/database/microservices/05-notification-audit-service-db.sql' }
                'Iot' { $iot }
            }
            $baseLoads = @($global:CanonicalSetupTest_calls | Where-Object { $_.Sql.Trim() -ceq $base.Trim() }).Count
            Assert-True ($baseLoads -eq [int]($state -eq 'empty')) "$service/$state must load full base only for an empty DB."
            Assert-True (!$sql.Contains('DROP TABLE') -and !$sql.Contains('DROP DATABASE') -and !$sql.Contains('TRUNCATE ')) 'Destructive SQL reached runner.'
            if ($service -eq 'Parking') {
                Assert-True ($sql.Contains('-- BEGIN SPARK-244 facility-transactional-outbox')) 'Existing Facility DB does not receive the outbox upgrade.'
                Assert-True ($sql.Contains('DO $preflight$') -and $sql.Contains('DO $verify$')) 'Outbox compatibility verification missing.'
                $quoted = @($global:CanonicalSetupTest_calls | Where-Object { $_.Sql -eq 'SELECT to_regclass(''public."InboxState"'') IS NOT NULL' })
                Assert-True ($quoted.Count -eq 1 -and '-c' -notin $quoted[0].Arguments) 'Quoted MassTransit identifiers must use stdin.'
                Assert-True ($sql.IndexOf('-- BEGIN SPARK-244 facility-transactional-outbox') -lt $sql.LastIndexOf('public."InboxState"')) 'Outbox verification precedes the additive upgrade.'
            }
            if ($service -eq 'Operation') {
                Assert-True ($sql.Contains('ADD COLUMN IF NOT EXISTS locked_until') -and $sql.Contains('CREATE TABLE IF NOT EXISTS site_event_sequences')) 'Operations lease or sequence allocator upgrade missing.'
            }
            if ($service -eq 'Iot' -and $state -eq 'current') {
                Assert-True (!$sql.Contains('ALTER TABLE') -and !$sql.Contains('UPDATE assistant') -and !$sql.Contains('CREATE TABLE')) 'Existing IoT/Assistant data must not be auto-converted.'
            }
        }
    }
    $global:CanonicalSetupTest_probeState = 'legacy'
    $global:CanonicalSetupTest_calls.Clear()
    $rejected = $false
    try { $null = & $runner -Service Parking -SchemaRoot $root -EnvPath $testEnv }
    catch { $rejected = $_.Exception.Message.Contains('legacy schema layout') }
    Assert-True ($rejected -and $global:CanonicalSetupTest_calls.Count -eq 1) 'Legacy base must fail before feature writers.'

    $global:CanonicalSetupTest_probeState = 'current'
    $global:CanonicalSetupTest_failOutbox = $true
    $global:CanonicalSetupTest_calls.Clear()
    $rejected = $false
    try { $null = & $runner -Service Parking -SchemaRoot $root -EnvPath $testEnv }
    catch { $rejected = $_.Exception.Message.Contains('Facility transactional outbox upgrade failed') }
    Assert-True $rejected 'Incompatible Facility outbox must stop setup.'
    Assert-True (!($global:CanonicalSetupTest_calls.Sql -join "`n").Contains('-- SPARK-238 site-model additive')) 'Runner continued after failed outbox migration.'

    $global:CanonicalSetupTest_failOutbox = $false
    $global:CanonicalSetupTest_missingRelation = $true
    $rejected = $false
    try { $null = & $runner -Service Parking -SchemaRoot $root -EnvPath $testEnv }
    catch { $rejected = $_.Exception.Message.Contains('Missing required Parking relation "InboxState"') }
    Assert-True $rejected 'Missing quoted InboxState must fail verification.'
    Write-Host 'PASS: canonical init mounts, migration parity, empty/current runner paths, legacy rejection, outbox failure, quoted identifiers; no Docker/DB.'
} finally {
    Restore-JwtSigningEnvironment $originalSigningEnvironment
    # Only the exact fixture file/directory created above; never touch schema volumes.
    Remove-Item -LiteralPath $testEnv -Force
    Remove-Item -LiteralPath $scratch
    Remove-Variable -Scope Global -Name CanonicalSetupTest_calls,CanonicalSetupTest_probeState,CanonicalSetupTest_failOutbox,CanonicalSetupTest_missingRelation
}
