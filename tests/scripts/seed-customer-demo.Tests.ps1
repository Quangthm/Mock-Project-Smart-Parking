#requires -Version 7.5
# No Pester/dependency, Docker command or database connection is used.
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$root = Split-Path (Split-Path $PSScriptRoot)
$tokens=$null; $errors=$null
$ast=[Management.Automation.Language.Parser]::ParseFile((Join-Path $root 'scripts/seed-customer-demo.ps1'),[ref]$tokens,[ref]$errors)
if ($errors.Count) { throw ($errors.Message -join '; ') }
# Import function definitions without running the runner's top-level executable body.
foreach ($definition in $ast.FindAll({param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst]},$false)) {
    . ([scriptblock]::Create($definition.Extent.Text))
}
$passed=0
function Check([bool]$Condition,[string]$Message) {
    if (!$Condition) { throw $Message }; $script:passed++
}
function Reject([scriptblock]$Action,[string]$Expected) {
    try { & $Action } catch {
        if ($_.Exception.Message -notmatch $Expected) { throw }
        $script:passed++; return
    }
    throw "Expected rejection: $Expected"
}

$ApprovedPlanHash='a'*64; $AcceptReferenceLocations=$true; $AcknowledgeMaintenance=$true; $WithoutLive=$false
$report=@{planHash='a'*64; referenceTime=[DateTimeOffset]::UtcNow.ToString('O')}
Assert-ApplyApproval $report; Check $true 'Valid approval'
$ApprovedPlanHash='b'*64; Reject {Assert-ApplyApproval $report} 'exact -ApprovedPlanHash'; $ApprovedPlanHash='a'*64
$AcceptReferenceLocations=$false; Reject {Assert-ApplyApproval $report} 'AcceptReferenceLocations'; $AcceptReferenceLocations=$true
$AcknowledgeMaintenance=$false; Reject {Assert-ApplyApproval $report} 'AcknowledgeMaintenance'; $AcknowledgeMaintenance=$true
$report.referenceTime='2026-01-01T00:00:00+07:00'; Reject {Assert-ApplyApproval $report} 'fresh explicit ReferenceTime'
$WithoutLive=$true; Assert-ApplyApproval $report; Check $true 'Historical-only preview does not require current occupancy'; $WithoutLive=$false

$phases=[ordered]@{'01-user'='user';'02-facility'='facility';'03-payment'='payment';'04-operations'='operations';'05-notification'='notification';'06-publication'='facility'}
$states=[ordered]@{}; $phaseStates=[ordered]@{}
foreach ($phase in $phases.Keys) { $states[$phase]='FRESH'; $phaseStates[$phase]='pending' }
$containers=@{user='u';facility='f'}
Assert-Replay $states $null $report $containers; Check $true 'Fresh target'
$states['01-user']='EXACT'; Reject {Assert-Replay $states $null $report $containers} 'without a matching receipt'
$receipt=@{planHash=$report.planHash; containers=@{facility='f';user='u'}; phases=$phaseStates}
Assert-Replay $states $receipt $report $containers; Check $true 'Container comparison ignores map ordering'
$receipt.phases['06-publication']='committed'; Reject {Assert-Replay $states $receipt $report $containers} 'withdrawn data'
$receipt.phases['06-publication']='unknown'; Reject {Assert-Replay $states $receipt $report $containers} 'withdrawn data'
$receipt.phases['06-publication']='pending'
$receipt.containers.user='other'; Reject {Assert-Replay $states $receipt $report $containers} 'another plan or target'; $receipt.containers.user='u'
$receipt.planHash='c'*64; Reject {Assert-Replay $states $receipt $report $containers} 'another plan or target'; $receipt.planHash=$report.planHash

# Hash the exact SQL text read, so a changed generated file is refused.
$testFolder=Join-Path ([IO.Path]::GetTempPath()) ('smartpark-seed-test-' + [guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory -Path $testFolder
$testSql=Join-Path $testFolder 'unit.check.sql'
try {
    $OutputDirectory=$testFolder
    [IO.File]::WriteAllText($testSql,"SELECT 1;`n",[Text.UTF8Encoding]::new($false))
    $report.sqlHashes=@{'unit.check.sql'=(Get-FileHash -LiteralPath $testSql -Algorithm SHA256).Hash.ToLowerInvariant()}
    Check ((Read-SeedSql 'unit' 'check') -eq "SELECT 1;`n") 'Unchanged SQL is accepted'
    [IO.File]::WriteAllText($testSql,'SELECT 2;',[Text.UTF8Encoding]::new($false))
    Reject {Read-SeedSql 'unit' 'check'} 'SQL changed after Preview'
} finally {
    [IO.File]::Delete($testSql)
    [IO.Directory]::Delete($testFolder)
}

# Target identity checks with a completely in-memory Docker substitute.
$IsolatedProject='demo-test'; $containers=@{}; $fault=''
function Invoke-Docker([string[]]$Arguments) {
    $joined=$Arguments -join ' '
    if ($joined -eq 'context show') { return 'desktop-linux' }
    if ($Arguments[0] -eq 'context') {
        return $(if ($fault -eq 'remote') {'tcp://untrusted:2375'} else {'npipe:////./pipe/docker_engine'})
    }
    if ($Arguments[0] -eq 'volume') {
        $service=$Arguments[-1].Replace('demo-test_','').Replace('-schema-data','')
        return @{ 'com.docker.compose.project'='demo-test'; 'com.docker.compose.volume'="$service-schema-data" } | ConvertTo-Json -Compress
    }
    if ($Arguments[0] -eq 'ps') {
        if ($joined -match 'network=') { return @('id-user','id-facility','id-operations','id-payment','id-notification') + $(if ($fault -eq 'application') {'id-app'}) }
        if ($joined -match 'service=([a-z]+)-db') { return 'id-' + $Matches[1] }
        if ($joined -match 'volume=') { return 'only-owner' }
    }
    if ($Arguments[0] -eq 'inspect') {
        if ($joined -match '\.Id') { return $Arguments[-1] }
        if ($joined -match '\.NetworkSettings.Networks') { return '{"demo-test_default":{}}' }
        if ($joined -match 'index .Config.Labels') { return 'demo-test/application' }
        $service=$Arguments[-1].Replace('id-','')
        $labels=@{'com.docker.compose.project'=$(if($fault -eq 'project'){'wrong'}else{'demo-test'});'com.docker.compose.service'="$service-db"} | ConvertTo-Json -Compress
        $mounts=ConvertTo-Json -Compress -InputObject @(@{Type='volume';Destination='/var/lib/postgresql/data';Name="demo-test_$service-schema-data"})
        $ports=@{'5432/tcp'=@(@{HostIp=$(if($fault -eq 'public-port'){'0.0.0.0'}else{'127.0.0.1'});HostPort='5441'})} | ConvertTo-Json -Compress
        return "$labels|$mounts|$ports|$(if($fault -eq 'image'){'postgres:latest'}else{'postgres:16-alpine'})"
    }
    throw 'Unexpected mock Docker call'
}
$savedOverrides=@{}
try {
    foreach ($name in 'DOCKER_HOST','PGHOST','PGSERVICE') {
        $savedOverrides[$name]=[Environment]::GetEnvironmentVariable($name)
        [Environment]::SetEnvironmentVariable($name,$null)
    }
    Resolve-Target; Check ($containers.Count -eq 5) 'All five pinned DB identities'
    foreach ($case in @(@('remote','recognized local'),@('project','Unexpected Compose'),@('image','Unexpected Compose'),@('public-port','Unexpected Compose'),@('application','quiescent'))) {
        $fault=$case[0]; $containers=@{}; Reject {Resolve-Target} $case[1]
    }
    $fault=''; [Environment]::SetEnvironmentVariable('PGHOST','override.invalid')
    Reject {Resolve-Target} 'Remove connection overrides'
} finally {
    foreach ($name in $savedOverrides.Keys) { [Environment]::SetEnvironmentVariable($name,$savedOverrides[$name]) }
}

# Exercise the actual production calculator, including timezone and fee rounding.
$null=Import-Pricing
$calculator=[SmartParking.PaymentService.Domain.Pricing.ParkingPricingCalculator]::new()
$blocks=[SmartParking.PaymentService.Domain.Pricing.TimeBlockRule[]]@(
    [SmartParking.PaymentService.Domain.Pricing.TimeBlockRule]::new('DAY',[TimeOnly]::new(6,0),[TimeOnly]::new(22,0),19500),
    [SmartParking.PaymentService.Domain.Pricing.TimeBlockRule]::new('NIGHT',[TimeOnly]::new(22,0),[TimeOnly]::new(6,0),27500))
$policy=[SmartParking.PaymentService.Domain.Pricing.PricingPolicySnapshot]::new([guid]::NewGuid(),'Golden CAR',1,'CAR',15,$blocks,'Asia/Ho_Chi_Minh','HALF_UP_THOUSAND')
$instant=[DateTimeOffset]::Parse('2026-08-05T10:00:00+07:00')
foreach ($case in @(@(15,0),@(60,20000),@(118,38000))) {
    $request=[SmartParking.PaymentService.Domain.Pricing.PricingCalculationRequest]::new([guid]::NewGuid(),[guid]::NewGuid(),'CAR',$instant,$instant.AddMinutes($case[0]),$policy,$null,$null)
    $result=$calculator.Calculate($request)
    Check ($result.FinalAmountVnd -eq $case[1]) "Production pricing for $($case[0]) minutes"
    Check ($result.LocalEntryTime.Hour -eq 10 -and $result.LocalEntryTime.Offset.TotalHours -eq 7) 'Vietnam pricing timestamp'
}
Write-Host "Passed $passed PowerShell runner/calculator assertions. No Docker/DB calls."
