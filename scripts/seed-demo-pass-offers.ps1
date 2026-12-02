[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$envFile = Join-Path $repoRoot '.env'
$composeFile = Join-Path $repoRoot 'compose.schema-integration.yml'

if (!(Test-Path -LiteralPath $envFile -PathType Leaf)) {
    throw "Missing $envFile. Run setup.ps1 first."
}

$settings = & (Join-Path $PSScriptRoot 'load-env.ps1') -EnvPath $envFile -NoExport
$ownerEmail = [string]$settings['SMARTPARK_OWNER_EMAIL']
if ([string]::IsNullOrWhiteSpace($ownerEmail)) { $ownerEmail = 'owner@smartpark.local' }
if ($ownerEmail -cnotmatch '^[^@\s]+@[^@\s]+$') { throw 'Invalid SMARTPARK_OWNER_EMAIL.' }

$composeArgs = @(
    'compose',
    '--project-name', 'smartpark-schema',
    '--env-file', $envFile,
    '-f', $composeFile
)
$running = & docker @composeArgs ps --status running --services 2>$null
if ($LASTEXITCODE -ne 0) {
    throw 'Cannot inspect schema containers. Start Docker Desktop and run setup.ps1.'
}
$running = @($running | ForEach-Object { ([string]$_).Trim() } | Where-Object { $_ })
foreach ($service in @('user-db', 'facility-db', 'operations-db', 'payment-db')) {
    if ($running -notcontains $service) {
        throw "Container '$service' is not running. Run setup.ps1 first."
    }
}

$values = @{
    tenant_id = 'a0000000-0000-4000-8000-000000000001'
    site_id = 'b0000000-0000-4000-8000-000000000001'
    plan_id = 'f1000000-0000-4000-8000-000000000001'
    plan_revision_id = 'f1000000-0000-4000-8000-000000000002'
    financial_term_id = 'f2000000-0000-4000-8000-000000000001'
    financial_revision_id = 'f2000000-0000-4000-8000-000000000002'
    policy_revision_id = 'f2000000-0000-4000-8000-000000000003'
    car_price = '500000'
    motorcycle_price = '300000'
    owner_email = $ownerEmail
}

function Invoke-SeedQuery {
    param(
        [Parameter(Mandatory)][string]$Service,
        [Parameter(Mandatory)][string]$DatabaseUser,
        [Parameter(Mandatory)][string]$DatabaseName,
        [Parameter(Mandatory)][string]$Sql,
        [switch]$TuplesOnly
    )

    $dockerArgs = $composeArgs + @(
        'exec', '-T', $Service, 'psql',
        '-U', $DatabaseUser,
        '-d', $DatabaseName,
        '-v', 'ON_ERROR_STOP=1',
        '-q'
    )
    if ($TuplesOnly) { $dockerArgs += @('-tA') }
    foreach ($key in $values.Keys) {
        $dockerArgs += @('-v', "$key=$($values[$key])")
    }

    $output = $Sql | & docker @dockerArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Database operation failed on $Service."
    }
    return (($output | Out-String).Trim())
}

$actorResult = Invoke-SeedQuery -Service 'user-db' -DatabaseUser 'smartpark_user' -DatabaseName 'smartpark_user' -TuplesOnly -Sql @'
SELECT count(*)::text || '|' || coalesce((array_agg(u.id::text))[1], '')
FROM users u
JOIN accounts a ON a.user_id = u.id
WHERE lower(u.email) = lower(:'owner_email')
  AND u.status = 'ACTIVE' AND u.deleted_at IS NULL
  AND a.status = 'ACTIVE' AND a.deleted_at IS NULL
  AND a.role_code = 'BUSINESS_OWNER' AND a.site_id IS NULL;
'@
$actorParts = @($actorResult -split '\|' | ForEach-Object { ([string]$_).Trim() })
if ($actorParts.Count -ne 2 -or $actorParts[0] -ne '1' -or
    $actorParts[1] -notmatch '^[0-9a-fA-F-]{36}$') {
    throw 'Expected exactly one active demo Owner account before seeding pass offers.'
}
$values['actor_id'] = $actorParts[1]

$siteCount = Invoke-SeedQuery -Service 'facility-db' -DatabaseUser 'smartpark_facility' -DatabaseName 'smartpark_facility' -TuplesOnly -Sql @'
SELECT count(*)::text
FROM parking_sites
WHERE id = :'site_id'::uuid
  AND tenant_id = :'tenant_id'::uuid
  AND status = 'ACTIVE';
'@
if ($siteCount -ne '1') {
    throw 'The active DEMO-HQ site was not found. Run scripts/seed-demo-site.ps1 first.'
}

$operationsSql = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'database\seeds\demo\07-monthly-pass-operations.sql') -Raw -Encoding UTF8
[void](Invoke-SeedQuery -Service 'operations-db' -DatabaseUser 'smartpark_operations' -DatabaseName 'smartpark_operations' -Sql $operationsSql)
$operationsCount = Invoke-SeedQuery -Service 'operations-db' -DatabaseUser 'smartpark_operations' -DatabaseName 'smartpark_operations' -TuplesOnly -Sql @'
SELECT count(*)::text
FROM parking_pass_plans p
JOIN parking_pass_plan_revisions r ON r.plan_id = p.id
WHERE p.id = :'plan_id'::uuid
  AND p.site_id = :'site_id'::uuid
  AND p.product_type = 'MONTHLY'
  AND p.is_enabled
  AND p.status = 'PUBLISHED'
  AND p.active_revision = 1
  AND r.id = :'plan_revision_id'::uuid
  AND r.revision_number = 1
  AND r.vehicle_types = '["CAR","MOTORCYCLE"]'::jsonb;
'@
if ($operationsCount -ne '1') {
    throw 'Operations demo pass seed verification failed.'
}

$paymentSql = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'database\seeds\demo\08-monthly-pass-payment.sql') -Raw -Encoding UTF8
[void](Invoke-SeedQuery -Service 'payment-db' -DatabaseUser 'smartpark_payment' -DatabaseName 'smartpark_payment' -Sql $paymentSql)
$paymentCount = Invoke-SeedQuery -Service 'payment-db' -DatabaseUser 'smartpark_payment' -DatabaseName 'smartpark_payment' -TuplesOnly -Sql @'
SELECT count(*)::text
FROM subscription_financial_terms t
JOIN subscription_financial_term_revisions r ON r.financial_term_id = t.id
JOIN policy_revisions p ON p.policy_id = t.id AND p.revision_number = r.revision_number
WHERE t.id = :'financial_term_id'::uuid
  AND t.site_id = :'site_id'::uuid
  AND t.plan_id = :'plan_id'::uuid
  AND t.is_active
  AND t.active_revision = 1
  AND r.id = :'financial_revision_id'::uuid
  AND r.plan_revision = 1
  AND r.vehicle_prices = jsonb_build_array(
      jsonb_build_object('vehicleType', 'CAR', 'fullPeriodPrice', :'car_price'::numeric),
      jsonb_build_object('vehicleType', 'MOTORCYCLE', 'fullPeriodPrice', :'motorcycle_price'::numeric)
  )
  AND p.id = :'policy_revision_id'::uuid
  AND p.scope_id = :'site_id'::uuid;
'@
if ($paymentCount -ne '1') {
    throw 'Payment demo pass seed verification failed.'
}

Write-Host "Demo pass offers seeded for site $($values['site_id']): CAR=$($values['car_price']) VND, MOTORCYCLE=$($values['motorcycle_price']) VND." -ForegroundColor Green
