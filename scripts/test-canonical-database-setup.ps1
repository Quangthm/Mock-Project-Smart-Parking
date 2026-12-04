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
$pinId = 'a' * 64
$pinService = $null
$pinFault = $null
$originalDockerHost = $env:DOCKER_HOST

function Assert-True([bool]$Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
}
function Read-Sql([string]$Path) {
    return Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $root $Path)
}
function docker {
    $sql = @($input) -join "`n"
    $argv = @($args)
    $global:LASTEXITCODE = 0
    if ($pinService) {
        if (($argv[0..2] -join ' ') -ceq 'context inspect fixture') {
            if ($pinFault -eq 'endpoint') { return 'tcp://remote.invalid' }
            return 'unix:///var/run/docker.sock'
        }
        if (($argv[0..2] -join ' ') -ceq '--context fixture inspect' -and $argv[-1] -ceq $pinId) {
            if ($pinFault -eq 'labels') { return "$pinId|other-project|$pinService|true" }
            return "$pinId|fixture-project|$pinService|true"
        }
        Assert-True (($argv[0..5] -join ' ') -ceq "--context fixture exec -i $pinId psql") 'Pinned SQL escaped the validated container.'
    }
    # All other calls must execute psql through the mock.
    if ('exec' -notin $argv -or 'psql' -notin $argv) { throw 'Unexpected Docker operation.' }
    $c = [Array]::IndexOf($argv, '-c')
    if ($c -ge 0) { $sql = [string]$argv[$c + 1] }
    $global:CanonicalSetupTest_calls.Add([pscustomobject]@{ Sql = $sql; Arguments = $argv })
    if ($sql.Contains('pg_stat_activity')) {
        Assert-True ($sql.Contains('current_user=') -and $sql.Contains('current_database()=') -and $sql.Contains('server_version_num')) 'Incomplete database identity check.'
        if ($pinFault -eq 'identity') { return 'f' }
        return 't'
    }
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
    $env:DOCKER_HOST = $null
    $compose = Read-Sql 'compose.schema-integration.yml'
    $mountPattern = [regex]'(?m)^\s+- \./(scripts/database/[^:\s]+\.sql):/docker-entrypoint-initdb.d/[^\s]+'
    $mounts = $mountPattern.Matches($compose)
    Assert-True ($mounts.Count -eq 7) 'Six databases must load exactly seven canonical base files.'
    foreach ($mount in $mounts) {
        Assert-True ($mount.Groups[1].Value.StartsWith('scripts/database/microservices/')) 'Noncanonical init mount found.'
    }
    # Facility loads 02 and 03a into the same database. Names may repeat across services.
    foreach ($serviceBlock in ($compose -split '(?m)^  (?=[a-z]+-db:)')) {
        $tables = @{}
        foreach ($mount in $mountPattern.Matches($serviceBlock)) {
            $ddl = Read-Sql $mount.Groups[1].Value
            foreach ($table in [regex]::Matches($ddl, '(?im)^\s*CREATE TABLE\s+(?:IF NOT EXISTS\s+)?("[^"]+"|\w+)\s*\(')) {
                $name = $table.Groups[1].Value
                Assert-True (!$tables.ContainsKey($name)) "Duplicate canonical CREATE TABLE $name in one database."
                $tables[$name] = $true
            }
        }
    }
    $facility = Read-Sql 'scripts/database/microservices/02-facility-service-db.sql'
    $operation = Read-Sql 'scripts/database/microservices/03b-reservation-operations-service-db.sql'
    $iot = Read-Sql 'scripts/database/microservices/06-iot-recognition-service-db.sql'
    # Preserve the reviewed framework-derived preflight, DDL, constraints, indexes and post-verifier byte-for-byte.
    $legacyOutbox = Read-Sql 'scripts/database/integration/facility-transactional-outbox.sql'
    Assert-True ($facility.Contains($legacyOutbox.Substring($legacyOutbox.IndexOf('BEGIN;')).Trim())) 'Canonical Facility outbox differs from the reviewed migration.'
    $legacyRealtime = Read-Sql 'scripts/database/integration/realtime-outbox.sql'
    $activeStart = $legacyRealtime.IndexOf('CREATE TABLE')
    $activeEnd = $legacyRealtime.IndexOf('-- Per-site outbox sequence allocator')
    $activeDdl = $legacyRealtime.Substring($activeStart, $activeEnd - $activeStart)
    # Compare SQL independently of historical event-name comments.
    $activeDdl = [regex]::Replace($activeDdl, '[^\S\r\n]*--[^\r\n]*', '').Trim()
    $canonicalRealtime = [regex]::Replace($operation, '[^\S\r\n]*--[^\r\n]*', '')
    Assert-True ($canonicalRealtime.Contains($activeDdl)) 'Active Operations realtime DDL differs from its reviewed source.'
    $seed = Read-Sql 'scripts/seed-mvp-data.ps1'
    $runnerSource = Read-Sql 'scripts/apply-workflow-migrations.ps1'
    $sectionCalls = [regex]::Matches($runnerSource, "Invoke-CanonicalSqlSection -ScriptRelativePath '([^']+)' -StartMarker '([^']+)' -EndMarker '([^']+)'")
    Assert-True ($sectionCalls.Count -eq 6) 'Unexpected number of Facility/Operations additive sections.'
    foreach ($call in $sectionCalls) {
        $ddl = Read-Sql $call.Groups[1].Value
        $begin = $call.Groups[2].Value
        $end = $call.Groups[3].Value
        foreach ($marker in @($begin,$end)) {
            Assert-True ([regex]::Matches($ddl, [regex]::Escape($marker)).Count -eq 1) "Missing or duplicate canonical marker $marker."
        }
        Assert-True ($ddl.IndexOf($begin) -lt $ddl.IndexOf($end)) "Invalid section order for $begin."
    }
    foreach ($retired in @('processed_events','slot_sequence_watermarks','occupancy_release_ledger','site_event_sequences')) {
        Assert-True (!(($facility + $operation + $seed + $runnerSource).Contains($retired))) "Retired schema prerequisite $retired."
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
            if ($service -in 'Parking','Operation') {
                foreach ($relation in @('InboxState','OutboxState','OutboxMessage')) {
                    $probe = 'SELECT to_regclass(''public."{0}"'') IS NOT NULL' -f $relation
                    $quoted = @($global:CanonicalSetupTest_calls | Where-Object { $_.Sql -ceq $probe })
                    Assert-True ($quoted.Count -eq 1 -and '-c' -notin $quoted[0].Arguments) "$service/$relation must use quoted SQL on stdin."
                }
                $marker = if ($service -eq 'Parking') { '-- BEGIN SPARK-244 facility-transactional-outbox' } else { '-- BEGIN SPARK-244 realtime-outbox' }
                Assert-True ([regex]::Matches($sql, $marker).Count -eq 1) "$service/$state must apply its outbox section exactly once."
            }
            if ($service -eq 'Parking') {
                Assert-True ($sql.Contains('-- BEGIN SPARK-244 facility-transactional-outbox')) 'Existing Facility DB does not receive the outbox upgrade.'
                Assert-True ($sql.Contains('DO $preflight$') -and $sql.Contains('DO $verify$')) 'Outbox compatibility verification missing.'
                Assert-True ($sql.IndexOf('-- BEGIN SPARK-244 facility-transactional-outbox') -lt $sql.LastIndexOf('public."InboxState"')) 'Outbox verification precedes the additive upgrade.'
            }
            if ($service -eq 'Operation') {
                Assert-True ($sql.Contains('ADD COLUMN IF NOT EXISTS locked_until') -and $sql.Contains('DO $verify_realtime$')) 'Operations lease or outbox shape verifier missing.'
            }
            if ($service -eq 'Iot' -and $state -eq 'current') {
                Assert-True (!$sql.Contains('ALTER TABLE') -and !$sql.Contains('UPDATE assistant') -and !$sql.Contains('CREATE TABLE')) 'Existing IoT/Assistant data must not be auto-converted.'
            }
            $pinService = @{User='user-db'; Parking='facility-db'; Operation='operations-db'; Payment='payment-db'; Notification='notification-db'; Iot='iot-db'}[$service]
            $global:CanonicalSetupTest_calls.Clear()
            $null = & $runner -Service $service -SchemaRoot $root -EnvPath $testEnv -ProjectName fixture-project -DockerContext fixture -ContainerId $pinId
            $pinnedSql = @($global:CanonicalSetupTest_calls | Select-Object -Skip 1 | ForEach-Object { $_.Sql }) -join "`n"
            Assert-True ($global:CanonicalSetupTest_calls[0].Sql.Contains('pg_stat_activity') -and $pinnedSql -ceq $sql) "$service/$state pinned routing differs."
            $pinService = $null
        }
    }
    $pinService = 'facility-db'
    $pinArgs = @{Service='Parking'; SchemaRoot=$root; EnvPath=$testEnv; ProjectName='fixture-project'; DockerContext='fixture'; ContainerId=$pinId}
    foreach ($missing in @('DockerContext','ContainerId')) {
        $incomplete = $pinArgs.Clone()
        $incomplete.Remove($missing)
        $rejected = $false
        try { $null = & $runner @incomplete } catch { $rejected = $_.Exception.Message.Contains('requires both') }
        Assert-True $rejected "Unpaired $missing accepted."
    }
    foreach ($pinFault in @('endpoint','labels','identity')) {
        $global:CanonicalSetupTest_calls.Clear()
        $rejected = $false
        try { $null = & $runner @pinArgs } catch {
            $expected = @{endpoint='recognized local Docker context'; labels='does not match'; identity='identity or quiescence check failed'}[$pinFault]
            $rejected = $_.Exception.Message.Contains($expected)
        }
        Assert-True ($rejected -and $global:CanonicalSetupTest_calls.Count -eq [int]($pinFault -eq 'identity')) "Pinned $pinFault did not stop before the state probe."
    }
    $pinService = $null
    $pinFault = $null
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
    Write-Host 'PASS: canonical init mounts, migration parity, Compose/pinned empty/current paths and identity guards, legacy rejection, outbox failure, quoted identifiers; no Docker/DB.'
} finally {
    $env:DOCKER_HOST = $originalDockerHost
    Restore-JwtSigningEnvironment $originalSigningEnvironment
    # Only the exact fixture file/directory created above; never touch schema volumes.
    Remove-Item -LiteralPath $testEnv -Force
    Remove-Item -LiteralPath $scratch
    Remove-Variable -Scope Global -Name CanonicalSetupTest_calls,CanonicalSetupTest_probeState,CanonicalSetupTest_failOutbox,CanonicalSetupTest_missingRelation
}
