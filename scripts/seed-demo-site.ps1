[CmdletBinding()]
param(
    # Accepted for command-line parity with setup.ps1; this script never prompts.
    [switch]$NonInteractive,
    # Optional existing Driver for demo vehicle and reservation history fixtures.
    [string]$DriverEmail = 'driver@gmail.com'
)

$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path $PSScriptRoot -Parent
$envFile = Join-Path $taskRoot '.env'
$composeFile = Join-Path $taskRoot 'compose.schema-integration.yml'

if (!(Test-Path -LiteralPath $envFile -PathType Leaf)) {
    throw "Missing $envFile. Run setup.ps1 at the repository root first."
}

$settings = & (Join-Path $PSScriptRoot 'load-env.ps1') -EnvPath $envFile -NoExport
$ownerEmail = [string]$settings['SMARTPARK_OWNER_EMAIL']
$operatorEmail = [string]$settings['SMARTPARK_OPERATOR_EMAIL']
$driverEmail = $DriverEmail.Trim()
if ($driverEmail -cnotmatch '^[^@\s]+@[^@\s]+$') { throw 'Invalid DriverEmail.' }
if ([string]::IsNullOrWhiteSpace($ownerEmail)) { $ownerEmail = 'owner@smartpark.local' }
if ([string]::IsNullOrWhiteSpace($operatorEmail)) { $operatorEmail = 'operator@smartpark.local' }
if ($ownerEmail -cnotmatch '^[^@\s]+@[^@\s]+$') { throw "Invalid SMARTPARK_OWNER_EMAIL: $ownerEmail" }
if ($operatorEmail -cnotmatch '^[^@\s]+@[^@\s]+$') { throw "Invalid SMARTPARK_OPERATOR_EMAIL: $operatorEmail" }
if ($ownerEmail -eq $operatorEmail) { throw 'Owner and operator demo emails must differ.' }

$ids = @{
    tenant_id = 'a0000000-0000-4000-8000-000000000001'
    site_id   = 'b0000000-0000-4000-8000-000000000001'
    floor_id  = 'c0000000-0000-4000-8000-000000000001'
    zone_id   = 'c0000000-0000-4000-8000-000000000002'
    slot1     = 'd0000000-0000-4000-8000-000000000001'
    slot2     = 'd0000000-0000-4000-8000-000000000002'
    slot3     = 'd0000000-0000-4000-8000-000000000003'
    slot4     = 'd0000000-0000-4000-8000-000000000004'
    slot5     = 'd0000000-0000-4000-8000-000000000005'
    slot6     = 'd0000000-0000-4000-8000-000000000006'
    slot7     = 'd0000000-0000-4000-8000-000000000007'
    slot8     = 'd0000000-0000-4000-8000-000000000008'
    owner_email = $ownerEmail
    operator_email = $operatorEmail
    driver_email = $driverEmail
    driver_vehicle_id = 'e0000000-0000-4000-8000-000000000001'
}

$composeArgs = @(
    'compose',
    '--project-name', 'smartpark-schema',
    '--env-file', $envFile,
    '-f', $composeFile
)

Write-Host '[1/7] Checking schema containers...' -ForegroundColor Cyan
$running = & docker @composeArgs ps --status running --services 2>$null
if ($LASTEXITCODE -ne 0) {
    throw 'Cannot inspect schema containers. Start Docker Desktop, then run setup.ps1.'
}
$running = @($running | ForEach-Object { ([string]$_).Trim() } | Where-Object { $_ })
foreach ($service in @('user-db','facility-db','operations-db')) {
    if ($running -notcontains $service) {
        throw "Container for service '$service' is not running. Run setup.ps1 first."
    }
}
Write-Host '      OK (user-db, facility-db, operations-db)' -ForegroundColor DarkGray

Write-Host '[2/7] Resolving demo accounts...' -ForegroundColor Cyan
Write-Host "      owner=$ownerEmail operator=$operatorEmail driver=$driverEmail" -ForegroundColor DarkGray
$accountCheckSql = @'
SELECT
  (SELECT count(DISTINCT a.id)
     FROM users u
     JOIN accounts a ON a.user_id = u.id
    WHERE lower(u.email) = lower(:'owner_email')
      AND u.deleted_at IS NULL
      AND a.deleted_at IS NULL
      AND a.role_code = 'BUSINESS_OWNER')::text
  || '|' ||
  (SELECT count(DISTINCT a.id)
     FROM users u
     JOIN accounts a ON a.user_id = u.id
    WHERE lower(u.email) = lower(:'operator_email')
      AND u.deleted_at IS NULL
      AND a.deleted_at IS NULL
      AND a.role_code = 'SITE_OPERATOR')::text
  || '|' ||
  (SELECT CASE
            WHEN count(*) = 1 AND count(*) FILTER (WHERE u.deleted_at IS NULL AND u.status = 'ACTIVE') = 1
            THEN 1 ELSE 0
          END
     FROM users u
     JOIN accounts a ON a.user_id = u.id
    WHERE lower(u.email) = lower(:'driver_email')
      AND a.deleted_at IS NULL
      AND a.status = 'ACTIVE'
      AND a.role_code = 'DRIVER')::text;
'@
$checkArgs = $composeArgs + @(
    'exec', '-T', 'user-db', 'psql', '-U', 'smartpark_user', '-d', 'smartpark_user',
    '-v', 'ON_ERROR_STOP=1',
    '-v', "owner_email=$ownerEmail",
    '-v', "operator_email=$operatorEmail",
    '-v', "driver_email=$driverEmail",
    '-tA'
)
$accountCheck = $accountCheckSql | & docker @checkArgs
if ($LASTEXITCODE -ne 0) {
    throw 'Failed to inspect UserDb accounts. Check the user-db container and setup.ps1.'
}
$accountText = (($accountCheck | Out-String).Trim())
$accountParts = @($accountText -split '\|' | ForEach-Object { ([string]$_).Trim() })
if ($accountParts.Count -ne 3 -or $accountParts[2] -notin @('0','1')) {
    throw "Unexpected demo account check result: $accountText"
}
if ($accountParts[0] -ne '1' -or $accountParts[1] -ne '1') {
    Write-Host '      Expected exactly one Owner and one Operator demo account in UserDb.' -ForegroundColor Red
    Write-Host '      Start UserService once so DataSeeder creates them:' -ForegroundColor Yellow
    Write-Host '        .\scripts\run-app-service.ps1 -Service User -NoLogWindow' -ForegroundColor Yellow
    Write-Host '      Wait for UserService to become healthy, then rerun this script.' -ForegroundColor Yellow
    exit 2
}
$seedDriverFixtures = $accountParts[2] -eq '1'
$driverHistorySeeded = $false
Write-Host '      OK (1 owner, 1 operator)' -ForegroundColor DarkGray
if ($seedDriverFixtures) {
    Write-Host "      OK (optional Driver: $driverEmail)" -ForegroundColor DarkGray
}
else {
    Write-Warning "No unambiguous active Driver account found for $driverEmail. Skipping optional vehicle and reservation history."
    # 01-identity.sql inserts the vehicle only when driver_email matches an active
    # DRIVER account. Pass a unique non-email sentinel so that insertion selects
    # no account, without changing the shared SQL file or the requested email.
    $ids['driver_email'] = '__skip_driver_fixture_' + [guid]::NewGuid().ToString('N')
}

function Invoke-SeedFile {
    param(
        [Parameter(Mandatory)][string]$Service,
        [Parameter(Mandatory)][string]$DatabaseUser,
        [Parameter(Mandatory)][string]$DatabaseName,
        [Parameter(Mandatory)][string]$Path
    )

    $sql = Get-Content -LiteralPath $Path -Raw -Encoding UTF8
    $psqlArgs = $composeArgs + @(
        'exec', '-T', $Service, 'psql',
        '-U', $DatabaseUser,
        '-d', $DatabaseName,
        '-v', 'ON_ERROR_STOP=1',
        '-q'
    )
    foreach ($key in $ids.Keys) {
        $psqlArgs += @('-v', "$key=$($ids[$key])")
    }
    $sql | & docker @psqlArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Seed failed: $Path (transaction rolled back by ON_ERROR_STOP)."
    }
}

function Get-SeedCounts {
    param(
        [Parameter(Mandatory)][string]$Service,
        [Parameter(Mandatory)][string]$DatabaseUser,
        [Parameter(Mandatory)][string]$DatabaseName,
        [Parameter(Mandatory)][string]$Sql
    )

    $psqlArgs = $composeArgs + @(
        'exec', '-T', $Service, 'psql',
        '-U', $DatabaseUser,
        '-d', $DatabaseName,
        '-v', 'ON_ERROR_STOP=1',
        '-tA',
        '-q'
    )
    foreach ($key in $ids.Keys) {
        $psqlArgs += @('-v', "$key=$($ids[$key])")
    }
    $output = $Sql | & docker @psqlArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Verification query failed on $Service."
    }
    return (($output | Out-String).Trim())
}

function Assert-Counts {
    param(
        [Parameter(Mandatory)][string]$Label,
        [Parameter(Mandatory)][string]$Actual,
        [Parameter(Mandatory)][string[]]$Expected
    )

    $actualParts = @($Actual -split '\|' | ForEach-Object { ([string]$_).Trim() })
    if ($actualParts.Count -ne $Expected.Count) {
        throw "$Label count mismatch: expected $($Expected -join '|'), got $Actual"
    }
    for ($i = 0; $i -lt $Expected.Count; $i++) {
        if ($actualParts[$i] -ne $Expected[$i]) {
            throw "$Label count mismatch: expected $($Expected -join '|'), got $Actual"
        }
    }
}

$demoDir = Join-Path $PSScriptRoot 'database/seeds/demo'

Write-Host '[3/7] Seeding identity DB...' -ForegroundColor Cyan
Invoke-SeedFile -Service 'user-db' -DatabaseUser 'smartpark_user' -DatabaseName 'smartpark_user' -Path (Join-Path $demoDir '01-identity.sql')
$identityCounts = Get-SeedCounts -Service 'user-db' -DatabaseUser 'smartpark_user' -DatabaseName 'smartpark_user' -Sql @'
SELECT
  (SELECT count(*) FROM tenants WHERE id = :'tenant_id'::uuid)::text || '|' ||
  (SELECT count(DISTINCT a.id)
     FROM accounts a JOIN users u ON u.id = a.user_id
    WHERE lower(u.email) = lower(:'owner_email')
      AND a.tenant_id = :'tenant_id'::uuid
      AND u.status = 'ACTIVE' AND u.deleted_at IS NULL
      AND a.status = 'ACTIVE' AND a.deleted_at IS NULL
      AND a.role_code = 'BUSINESS_OWNER' AND a.site_id IS NULL)::text || '|' ||
  (SELECT count(*)
     FROM operator_grants g
     JOIN accounts a ON a.id = g.account_id
     JOIN users u ON u.id = a.user_id
    WHERE lower(u.email) = lower(:'operator_email')
      AND a.tenant_id = :'tenant_id'::uuid
     AND a.deleted_at IS NULL)::text || '|' ||
  (SELECT count(*)
     FROM vehicles v
     JOIN accounts a ON a.id = v.account_id
     JOIN users u ON u.id = a.user_id
     WHERE lower(u.email) = lower(:'driver_email')
      AND u.status = 'ACTIVE' AND u.deleted_at IS NULL
      AND a.status = 'ACTIVE'
      AND a.role_code = 'DRIVER'
      AND v.deleted_at IS NULL
      AND v.id = :'driver_vehicle_id'::uuid
      AND v.normalized_plate = '51A12345'
      AND a.deleted_at IS NULL)::text;
'@
$identityParts = @($identityCounts -split '\|' | ForEach-Object { ([string]$_).Trim() })
if ($identityParts.Count -ne 4 -or $identityParts[0] -ne '1' -or $identityParts[1] -ne '1' -or $identityParts[2] -ne '1') {
    throw "identity count mismatch: expected tenant=1 authorized owner=1 grant=1, got $identityCounts"
}
Write-Host '      OK (tenant + authorized owner + operator grant)' -ForegroundColor DarkGray
if ($seedDriverFixtures) {
    if ($identityParts[3] -ne '1') {
        throw "Driver vehicle count mismatch for $driverEmail. Expected the exact demo vehicle owned by this Driver; got $($identityParts[3]). Check for conflicting fixture ownership."
    }
    Write-Host '      OK (optional Driver vehicle 51A-123.45)' -ForegroundColor DarkGray
}
else {
    Write-Host '      SKIPPED (optional Driver vehicle)' -ForegroundColor DarkGray
}

Write-Host '[4/7] Seeding facility DB...' -ForegroundColor Cyan
Invoke-SeedFile -Service 'facility-db' -DatabaseUser 'smartpark_facility' -DatabaseName 'smartpark_facility' -Path (Join-Path $demoDir '02-facility.sql')
$facilityCounts = Get-SeedCounts -Service 'facility-db' -DatabaseUser 'smartpark_facility' -DatabaseName 'smartpark_facility' -Sql @'
SELECT
  (SELECT count(*) FROM parking_sites WHERE id = :'site_id'::uuid)::text || '|' ||
  (SELECT count(*) FROM spatial_units WHERE site_id = :'site_id'::uuid AND deleted_at IS NULL)::text || '|' ||
  (SELECT count(*) FROM parking_slots WHERE site_id = :'site_id'::uuid AND deleted_at IS NULL)::text || '|' ||
  (SELECT count(*) FROM spatial_unit_capacities WHERE site_id = :'site_id'::uuid)::text || '|' ||
  (SELECT count(*) FROM slot_compatibilities WHERE site_id = :'site_id'::uuid)::text;
'@
Assert-Counts -Label 'facility' -Actual $facilityCounts -Expected @('1','2','48','2','48')
Write-Host '      OK (1 site, 2 units, 48 slots)' -ForegroundColor DarkGray

Write-Host '[5/7] Seeding reservation DB...' -ForegroundColor Cyan
Invoke-SeedFile -Service 'operations-db' -DatabaseUser 'smartpark_operations' -DatabaseName 'smartpark_operations' -Path (Join-Path $demoDir '03-reservation.sql')
$reservationCounts = Get-SeedCounts -Service 'operations-db' -DatabaseUser 'smartpark_operations' -DatabaseName 'smartpark_operations' -Sql @'
SELECT
  (SELECT count(*) FROM site_capacity_pools
    WHERE tenant_id = :'tenant_id'::uuid AND site_id = :'site_id'::uuid)::text || '|' ||
  (SELECT count(*) FROM reservation_quota_configs
    WHERE tenant_id = :'tenant_id'::uuid AND site_id = :'site_id'::uuid
      AND vehicle_type IN ('CAR', 'MOTORCYCLE'))::text || '|' ||
  (SELECT count(*) FROM operational_policies
    WHERE tenant_id = :'tenant_id'::uuid AND site_id = :'site_id'::uuid
      AND is_active AND effective_from <= CURRENT_TIMESTAMP
      AND (effective_until IS NULL OR CURRENT_TIMESTAMP < effective_until))::text;
'@
Assert-Counts -Label 'reservation' -Actual $reservationCounts -Expected @('2','2','1')
Write-Host '      OK (2 pools, 2 demo quota rows, 1 effective policy)' -ForegroundColor DarkGray

Write-Host '[6/7] Seeding demo Driver reservation history...' -ForegroundColor Cyan
if (!$seedDriverFixtures) {
    Write-Host '      SKIPPED (no eligible optional Driver)' -ForegroundColor DarkGray
}
else {
    $driver = Get-SeedCounts -Service 'user-db' -DatabaseUser 'smartpark_user' -DatabaseName 'smartpark_user' -Sql @'
SELECT count(*)::text || '|' || coalesce(min(u.id::text), '') || '|' || coalesce(min(a.id::text), '')
FROM users u
JOIN accounts a ON a.user_id = u.id
WHERE lower(u.email) = lower(:'driver_email')
  AND u.deleted_at IS NULL AND u.status = 'ACTIVE'
  AND a.deleted_at IS NULL AND a.status = 'ACTIVE' AND a.role_code = 'DRIVER';
'@
    $driverParts = @($driver -split '\|')
    if ($driverParts[0] -eq '0') {
        Write-Warning "No active demo Driver Account found for $DriverEmail. Reservation history was skipped."
    }
    elseif ($driverParts[0] -ne '1' -or $driverParts.Count -ne 3) {
        Write-Warning "Expected exactly one active demo Driver Account for $DriverEmail. Reservation history was skipped."
    }
    else {
        $ids['driver_user_id'] = ([guid]$driverParts[1]).ToString()
        $ids['driver_account_id'] = ([guid]$driverParts[2]).ToString()
        $historySlots = Get-SeedCounts -Service 'facility-db' -DatabaseUser 'smartpark_facility' -DatabaseName 'smartpark_facility' -Sql @'
SELECT string_agg(id::text, '|' ORDER BY slot_code)
FROM parking_slots
WHERE tenant_id = :'tenant_id'::uuid AND site_id = :'site_id'::uuid AND deleted_at IS NULL
  AND slot_code IN ('CarParkingSpace_001', 'CarParkingSpace_002', 'CarParkingSpace_013',
                    'CarParkingSpace_014', 'CarParkingSpace_015');
'@
        $slotParts = @($historySlots -split '\|')
        if ($slotParts.Count -ne 5) {
            throw 'Expected five DEMO-HQ CAR slots for reservation history. Check the Facility demo seed.'
        }
        for ($i = 0; $i -lt $slotParts.Count; $i++) {
            $ids["history_slot$($i + 1)"] = ([guid]$slotParts[$i]).ToString()
        }
        $historyResult = Invoke-SeedFile -Service 'operations-db' -DatabaseUser 'smartpark_operations' -DatabaseName 'smartpark_operations' -Path (Join-Path $demoDir '06-reservation-history.sql')
        if ($historyResult -contains 'DEFERRED_PLATFORM_POLICY') {
            Write-Host '      DEFERRED (rerun after Platform Policy initialization)' -ForegroundColor DarkGray
        }
        else {
            $driverHistorySeeded = $true
            Write-Host "      OK (reservation history for $driverEmail)" -ForegroundColor DarkGray
        }
    }
}

Write-Host '[7/7] Demo data ready.' -ForegroundColor Green
Write-Host "      Site: DEMO-HQ ($($ids['site_id']))"
Write-Host "      Owner: $ownerEmail (password: SMARTPARK_OWNER_PASSWORD in .env)"
Write-Host "      Operator: $operatorEmail (password: SMARTPARK_OPERATOR_PASSWORD in .env)"
if ($seedDriverFixtures) {
    Write-Host "      Driver: $driverEmail (existing account; password unchanged); vehicle 51A-123.45"
    if (!$driverHistorySeeded) {
        Write-Host '      Optional reservation history was skipped. See step 6 for the reason.'
    }
}
else {
    Write-Host '      Driver fixtures: skipped (not required for demo site setup).'
    Write-Host '      To add them later, register an active Driver and rerun with -DriverEmail <email>.'
}
