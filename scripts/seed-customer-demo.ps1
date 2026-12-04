#requires -Version 7.5
<#
.SYNOPSIS
Compile and explicitly apply CUSTOMER-DEMO-V1 to a quiescent local Compose target.
.DESCRIPTION
Preview is offline. Verify is read-only. Apply requires the exact Preview hash,
an isolated Compose project, reference-location acknowledgement and maintenance.
No reset, deletion, migration, container lifecycle, provider call or SMTP is performed.
#>
[CmdletBinding()]
param(
    [ValidateSet('Preview','Verify','Apply')][string]$Mode = 'Preview',
    [string]$ReferenceTime,
    [switch]$WithoutLive,
    [ValidatePattern('^[a-z0-9][a-z0-9_-]*$')][string]$IsolatedProject,
    [ValidatePattern('^[a-f0-9]{64}$')][string]$ApprovedPlanHash,
    [switch]$AcceptReferenceLocations,
    [switch]$AcknowledgeMaintenance,
    [securestring]$FixturePassword,
    [string]$PythonExecutable = 'python',
    [string]$OutputDirectory,
    [string]$BackupDirectory
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$OutputEncoding = [Text.UTF8Encoding]::new($false)
$root = Split-Path $PSScriptRoot
$seed = Join-Path $PSScriptRoot 'database/seeds/customer-demo'
$containers = @{}
$phases = [ordered]@{'01-user'='user'; '02-facility'='facility'; '03-payment'='payment';
    '04-operations'='operations'; '05-notification'='notification'; '06-publication'='facility'}

function Invoke-Python([string[]]$Arguments) {
    & $PythonExecutable -B (Join-Path $seed 'compile_seed.py') @Arguments
    if ($LASTEXITCODE -ne 0) { throw 'Offline compilation failed; no database changes were made.' }
}

function Import-Pricing {
    if ([Environment]::Version.Major -lt 10) { throw 'Use PowerShell on .NET 10+ (the Codex bundled PowerShell is supported).' }
    $project = Join-Path $root 'src/Services/PaymentService/SmartParking.PaymentService.Domain'
    $name = 'SmartParking.PaymentService.Domain'
    $dll = @('Debug','Release') | ForEach-Object { Join-Path $project "bin/$_/net10.0/$name.dll" } |
        Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (!$dll) { throw 'Run dotnet build SmartParking.slnx --nologo before Preview.' }
    $newest = Get-ChildItem -LiteralPath $project -Recurse -File -Include '*.cs','*.csproj' |
        Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' } |
        Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
    if ($newest.LastWriteTimeUtc -gt (Get-Item -LiteralPath $dll).LastWriteTimeUtc) {
        throw 'Payment Domain assembly is stale. Build the current checkout before Preview.'
    }
    $null = [Reflection.Assembly]::LoadFrom($dll)
    return $dll
}

function Write-Pricing([string]$Dll) {
    $probes = Get-Content -Raw -LiteralPath (Join-Path $OutputDirectory 'pricing-probes.json') | ConvertFrom-Json -AsHashtable -DateKind String
    $calculator = [SmartParking.PaymentService.Domain.Pricing.ParkingPricingCalculator]::new()
    $calculations = [ordered]@{}
    foreach ($p in $probes) {
        $blocks = [SmartParking.PaymentService.Domain.Pricing.TimeBlockRule[]]@(
            [SmartParking.PaymentService.Domain.Pricing.TimeBlockRule]::new('DAY',[TimeOnly]::new(6,0),[TimeOnly]::new(22,0),[decimal]$p.day),
            [SmartParking.PaymentService.Domain.Pricing.TimeBlockRule]::new('NIGHT',[TimeOnly]::new(22,0),[TimeOnly]::new(6,0),[decimal]$p.night))
        $policy = [SmartParking.PaymentService.Domain.Pricing.PricingPolicySnapshot]::new(
            [guid]$p.tariffId, $p.tariffName, [int]$p.revision, 'CAR', [int]$p.grace, $blocks,
            'Asia/Ho_Chi_Minh', 'HALF_UP_THOUSAND')
        $request = [SmartParking.PaymentService.Domain.Pricing.PricingCalculationRequest]::new(
            [guid]$p.tenantId, [guid]$p.siteId, 'CAR', [DateTimeOffset]::Parse($p.entry),
            [DateTimeOffset]::Parse($p.exit), $policy, $null, $null)
        $calculations[$p.key] = $calculator.Calculate($request)
    }
    $relativeDll = [IO.Path]::GetRelativePath($root,$Dll).Replace('\','/')
    $hashes = @{}; $hashes[$relativeDll] = (Get-FileHash -LiteralPath $Dll -Algorithm SHA256).Hash.ToLowerInvariant()
    @{calculations=$calculations; assemblyHashes=$hashes} | ConvertTo-Json -Depth 30 |
        Set-Content -LiteralPath (Join-Path $OutputDirectory 'production-pricing.json') -Encoding utf8NoBOM
}

function Invoke-Docker([string[]]$Arguments) {
    # Never request Config.Env or print raw Docker errors (they can expose secrets).
    $result = & docker @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Docker $($Arguments[0]) failed. Verify the local engine and named project." }
    return $result
}

function Resolve-Target {
    if (!$IsolatedProject) { throw 'Specify -IsolatedProject for Verify/Apply.' }
    if ($env:DOCKER_HOST -or $env:PGHOST -or $env:PGSERVICE) { throw 'Remove connection overrides before selecting a local target.' }
    $context = Invoke-Docker @('context','show')
    $endpoint = Invoke-Docker @('context','inspect',$context,'--format','{{.Endpoints.docker.Host}}')
    if ($endpoint -notin 'npipe:////./pipe/docker_engine','npipe:////./pipe/dockerDesktopLinuxEngine','unix:///var/run/docker.sock') {
        throw 'A recognized local Docker endpoint is required.'
    }
    foreach ($service in 'user','facility','operations','payment','notification') {
        $ids = @(Invoke-Docker @('ps','-q','--filter',"label=com.docker.compose.project=$IsolatedProject",'--filter',"label=com.docker.compose.service=$service-db"))
        if ($ids.Count -ne 1) { throw "Expected one running $service-db in $IsolatedProject." }
        $info = (Invoke-Docker @('inspect','--format','{{json .Config.Labels}}|{{json .Mounts}}|{{json .NetworkSettings.Ports}}|{{.Config.Image}}',$ids[0])) -split '\|'
        $labels = $info[0] | ConvertFrom-Json -AsHashtable -DateKind String
        $mounts = $info[1] | ConvertFrom-Json -AsHashtable -DateKind String
        $ports = ($info[2] | ConvertFrom-Json -AsHashtable -DateKind String)['5432/tcp']
        $volume = @($mounts | Where-Object Destination -eq '/var/lib/postgresql/data')
        if ($labels['com.docker.compose.project'] -cne $IsolatedProject -or $labels['com.docker.compose.service'] -cne "$service-db" -or
            $info[3] -cne 'postgres:16-alpine' -or $volume.Count -ne 1 -or $volume[0].Type -ne 'volume' -or
            $volume[0].Name -cne "$($IsolatedProject)_$service-schema-data" -or !$ports -or
            @($ports | Where-Object HostIp -notin '127.0.0.1','::1').Count) {
            throw "Unexpected Compose identity, image, volume or port binding for $service."
        }
        $vlabels = (Invoke-Docker @('volume','inspect','--format','{{json .Labels}}',$volume[0].Name)) | ConvertFrom-Json -AsHashtable -DateKind String
        if ($vlabels['com.docker.compose.project'] -cne $IsolatedProject -or $vlabels['com.docker.compose.volume'] -cne "$service-schema-data") {
            throw "Unverified volume ownership for $service."
        }
        if (@(Invoke-Docker @('ps','-q','--filter',"volume=$($volume[0].Name)")).Count -ne 1) { throw "Shared volume for $service." }
        $containers[$service] = Invoke-Docker @('inspect','--format','{{.Id}}',$ids[0])
    }
    $networks = @{}
    foreach ($id in $containers.Values) {
        $attached = (Invoke-Docker @('inspect','--format','{{json .NetworkSettings.Networks}}',$id)) | ConvertFrom-Json -AsHashtable -DateKind String
        foreach ($net in $attached.Keys) { $networks[$net] = $true }
    }
    foreach ($net in $networks.Keys) {
        foreach ($id in @(Invoke-Docker @('ps','-q','--no-trunc','--filter',"network=$net"))) {
            if ($id -in $containers.Values) { continue }
            $tag = Invoke-Docker @('inspect','--format','{{index .Config.Labels "com.docker.compose.project"}}/{{index .Config.Labels "com.docker.compose.service"}}',$id)
            if ($tag -notin "$IsolatedProject/redis","$IsolatedProject/rabbitmq","$IsolatedProject/iot-db") {
                throw "Target must be quiescent: an application or unknown container is attached to $net."
            }
        }
    }
}

function Invoke-Database([string]$Service, [string]$Sql) {
    $db = 'smartpark_' + $Service
    $result = $Sql | & docker exec -i $containers[$Service] psql -X -qAt -v ON_ERROR_STOP=1 -v VERBOSITY=terse -U $db -d $db 2>&1
    if ($LASTEXITCODE -ne 0) {
        $safe = @('Conflicting policy history','Live plate already present','Partial phase','Fixture phase is missing',
            'identity, binding, timeline or state changed','natural key or scope collision','Support ticket number collision',
            'Operations concurrency constraints missing','User authorization migration missing',
            'Discovery migrations/triggers missing','Target must have no other client connections','Unexpected DB identity') |
            Where-Object { ($result -join "`n").Contains($_) } | Select-Object -First 1
        throw "$Service validation failed: $($safe ?? 'schema, constraint or connection failure'). Completion is unconfirmed; preserve data and run Verify."
    }
    return @($result | Where-Object { $_ -is [string] -and $_ -notmatch '^NOTICE:' })
}

function New-PasswordHashes {
    $project = Join-Path $root 'src/Services/UserService/SmartParking.UserService.Infrastructure'
    $assets = Get-Content -Raw -LiteralPath "$project/obj/project.assets.json" | ConvertFrom-Json -AsHashtable -DateKind String
    $package = @($assets.libraries.Keys | Where-Object { $_ -like 'BCrypt.Net-Next/*' })
    $version = ([xml](Get-Content -Raw "$project/SmartParking.UserService.Infrastructure.csproj")).Project.ItemGroup.PackageReference |
        Where-Object Include -eq 'BCrypt.Net-Next' | Select-Object -ExpandProperty Version
    if ($package.Count -ne 1 -or $package[0] -ne "BCrypt.Net-Next/$version") { throw 'Build/restore current UserService dependencies first.' }
    $dll = foreach ($dir in $assets.packageFolders.Keys) {
        $path = Join-Path $dir ($assets.libraries[$package[0]].path + '/lib/netstandard2.1/BCrypt-Net-Next.dll')
        if (Test-Path -LiteralPath $path) { $path; break }
    }
    if (!$dll) { throw 'Restored BCrypt assembly unavailable.' }
    Add-Type -Path $dll
    if (!$FixturePassword) { $FixturePassword = Read-Host 'Demo password (8-15 characters, upper/lowercase, digit and special)' -AsSecureString }
    $plain = [Net.NetworkCredential]::new('', $FixturePassword).Password
    $hashes = @{}
    try {
        if ($plain.Length -notin (8..15) -or $plain -cnotmatch '^(?=.*[a-z])(?=.*[A-Z])(?=.*[0-9])(?=.*[^A-Za-z0-9]).+$') { throw 'Invalid fixture password format.' }
        foreach ($a in $report.accounts) {
            $hashes[$a.userId] = [BCrypt.Net.BCrypt]::HashPassword($plain,12)
        }
    } finally { $plain = $null }
    return $hashes
}

function Backup-Target {
    if (!$BackupDirectory) {
        $privateRoot = if ($env:LOCALAPPDATA) { $env:LOCALAPPDATA } else { [Environment]::GetFolderPath('UserProfile') }
        $script:BackupDirectory = Join-Path $privateRoot "SmartPark/demo-seed-backups/$IsolatedProject/$([DateTimeOffset]::UtcNow.ToString('yyyyMMddTHHmmssfffffffZ'))"
    }
    $backupFull = [IO.Path]::GetFullPath($BackupDirectory)
    if ($backupFull.StartsWith($root + [IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or $backupFull -eq $root) {
        throw 'DB dumps contain credentials and private data. Choose a BackupDirectory outside the repository.'
    }
    $null = New-Item -ItemType Directory -Path $backupFull -Force
    $backups = @{}
    foreach ($service in $containers.Keys | Sort-Object) {
        $path = Join-Path $backupFull "$service.dump"
        if (Test-Path -LiteralPath $path) { throw 'Refuse to overwrite a prior backup.' }
        $start = [Diagnostics.ProcessStartInfo]::new('docker')
        $start.UseShellExecute=$false; $start.CreateNoWindow=$true
        $start.RedirectStandardOutput=$true; $start.RedirectStandardError=$true
        foreach ($a in @('exec',$containers[$service],'pg_dump','--no-owner','--no-acl','-Fc','-U',"smartpark_$service",'-d',"smartpark_$service")) { $start.ArgumentList.Add($a) }
        $process = [Diagnostics.Process]::Start($start)
        $errors = $process.StandardError.ReadToEndAsync()
        $stream = [IO.File]::Open($path,[IO.FileMode]::CreateNew)
        try { $process.StandardOutput.BaseStream.CopyTo($stream) } finally { $stream.Dispose() }
        $process.WaitForExit(); $null = $errors.GetAwaiter().GetResult()
        if ($process.ExitCode -ne 0 -or (Get-Item -LiteralPath $path).Length -lt 5) { throw "Backup failed for $service. No Apply phase has started." }
        $backups[$service] = @{path=$path; sha256=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()}
        $process.Dispose()
    }
    return $backups
}

function Save-Receipt {
    $temporary = $receiptPath + '.pending'
    $receipt | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $temporary -Encoding utf8NoBOM
    Move-Item -LiteralPath $temporary -Destination $receiptPath -Force
}

function Assert-ApplyApproval($Report) {
    if (!$ApprovedPlanHash -or $ApprovedPlanHash -cne $Report.planHash) { throw 'Apply requires the exact -ApprovedPlanHash from this Preview.' }
    if (!$AcceptReferenceLocations -or !$AcknowledgeMaintenance) { throw 'Apply requires -AcceptReferenceLocations and -AcknowledgeMaintenance.' }
    if (!$WithoutLive -and [Math]::Abs(([DateTimeOffset]::UtcNow - [DateTimeOffset]::Parse($Report.referenceTime)).TotalMinutes) -gt 30) {
        throw 'Live fixtures need a fresh explicit ReferenceTime (within 30 minutes). Preview it and approve its new hash.'
    }
}

function Assert-Replay($States, $Receipt, $Report, $Containers) {
    if ($Receipt) {
        if ($Receipt.planHash -cne $Report.planHash -or $Receipt.containers.Count -ne $Containers.Count -or
            @($Containers.Keys | Where-Object { $Receipt.containers[$_] -cne $Containers[$_] }).Count) {
            throw 'Receipt belongs to another plan or target. Preserve it and reconcile; do not overwrite it.'
        }
        foreach ($phase in $phases.Keys) {
            if (!$Receipt.phases.Contains($phase)) { throw 'Incomplete receipt; preserve and reconcile.' }
            if ($States[$phase] -eq 'FRESH' -and $Receipt.phases[$phase] -ne 'pending') {
                throw "$phase was previously attempted/committed but is now absent. Refuse to recreate progressed or withdrawn data."
            }
        }
    } elseif ('EXACT' -in $States.Values -and 'FRESH' -in $States.Values) {
        throw 'Partial cross-service fixture without a matching receipt. Preserve and reconcile before resuming.'
    }
}

function Read-SeedSql([string]$Phase, [string]$SqlMode) {
    $name = "$Phase.$SqlMode.sql"
    $sql = Get-Content -Raw -LiteralPath (Join-Path $OutputDirectory $name)
    $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($sql))).ToLowerInvariant()
    if ($hash -cne $report.sqlHashes[$name]) { throw 'Generated SQL changed after Preview. Refuse to execute it.' }
    return $sql
}

# Compile before discovering a target. Generated SQL contains placeholders, never real hashes.
if (!$OutputDirectory) { $OutputDirectory = Join-Path $root 'outputs/customer-demo-seed' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
if (!$OutputDirectory.StartsWith($root + [IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)) {
    throw 'OutputDirectory must be a child of this checkout; use a dedicated output folder.'
}
$arguments = @('--output',$OutputDirectory)
if ($ReferenceTime) { $arguments += @('--reference-time',$ReferenceTime) }
if ($WithoutLive) { $arguments += '--without-live' }
Invoke-Python ($arguments + '--probes')
$pricingDll = Import-Pricing
Write-Pricing $pricingDll
Invoke-Python ($arguments + @('--pricing',(Join-Path $OutputDirectory 'production-pricing.json')))
$report = Get-Content -Raw -LiteralPath (Join-Path $OutputDirectory 'preview.json') | ConvertFrom-Json -AsHashtable -DateKind String
Write-Host "PlanHash: $($report.planHash)"
Write-Host "Reference: $($report.referenceTime); live sessions: $($report.live.Count)"
Write-Host "Net collected: $($report.financials.netCollected) VND; pricing adjustments: $($report.pricingAdjustments.Count)"
Write-Host "Review: $(Join-Path $OutputDirectory 'preview.json')"
if ($Mode -eq 'Preview') { return }

if ($Mode -eq 'Apply') {
    Assert-ApplyApproval $report
}
Resolve-Target
$receiptPath = Join-Path $OutputDirectory "receipt-$IsolatedProject.json"
$states = [ordered]@{}
foreach ($phase in $phases.Keys) {
    $sqlMode = if ($Mode -eq 'Verify') { 'verify' } else { 'check' }
    $result = Invoke-Database $phases[$phase] (Read-SeedSql $phase $sqlMode)
    $marker = if ($Mode -eq 'Verify') { "$phase/VERIFY" } else { @($result | Where-Object { $_ -in 'FRESH','EXACT' }) | Select-Object -Last 1 }
    if ($Mode -eq 'Verify' -and $marker -notin $result) { throw "Missing $phase verification marker." }
    if ($Mode -ne 'Verify' -and !$marker) { throw "Missing $phase preflight marker." }
    $states[$phase] = $marker
}
if ($Mode -eq 'Verify') {
    Write-Host 'Verified all six phases (read-only). Runtime/API rehearsal is a separate check.'
    return
}

$receipt = $null
if (Test-Path -LiteralPath $receiptPath) {
    $receipt = Get-Content -Raw -LiteralPath $receiptPath | ConvertFrom-Json -AsHashtable -DateKind String
}
Assert-Replay $states $receipt $report $containers
if ('FRESH' -notin $states.Values) {
    Write-Host 'Exact replay: all fixture rows already match. No inserts or credential changes.'
    return
}
# Hash credentials only after every service has passed the read-only preflight.
$hashes = New-PasswordHashes
$backups = Backup-Target
if (!$receipt) {
    $phaseStates = [ordered]@{}; foreach ($phase in $phases.Keys) { $phaseStates[$phase]='pending' }
    $receipt = @{planHash=$report.planHash; project=$IsolatedProject; containers=$containers;
        referenceTime=$report.referenceTime; phases=$phaseStates; backups=@(); completed=$false}
}
$receipt.backups = @($receipt.backups) + @($backups)
Save-Receipt
foreach ($phase in $phases.Keys) {
    if ($states[$phase] -eq 'EXACT') { $receipt.phases[$phase]='committed'; Save-Receipt; continue }
    $sql = Read-SeedSql $phase 'apply'
    foreach ($id in $hashes.Keys) { $sql = $sql.Replace('__CUSTOMER_DEMO_PASSWORD_HASH__' + $id,$hashes[$id]) }
    $receipt.phases[$phase]='committing'; Save-Receipt
    try {
        $result = Invoke-Database $phases[$phase] $sql
        if ("$phase/APPLY" -notin $result) { throw 'Commit marker was not received.' }
        $receipt.phases[$phase]='committed'; Save-Receipt
        Write-Host "$phase committed."
    } catch {
        $receipt.phases[$phase]='unknown'; Save-Receipt
        throw "Stopped at $phase; earlier service commits are preserved. $($_.Exception.Message)"
    } finally { $sql = $null }
}
$hashes.Clear()
foreach ($phase in $phases.Keys) {
    $result = Invoke-Database $phases[$phase] (Read-SeedSql $phase 'verify')
    if ("$phase/VERIFY" -notin $result) { throw "Missing final $phase verification marker." }
}
$receipt.completed=$true; Save-Receipt
Write-Host 'Applied and verified CUSTOMER-DEMO-V1. Review pricing-bindings.json and rehearse the live API/UI flows.'
