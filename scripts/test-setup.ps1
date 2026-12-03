# Run in Windows PowerShell 5.1. All writes go to a scratch checkout; CLI/secrets are doubles.
param()
$ErrorActionPreference = 'Stop'
$sourceRoot = Split-Path $PSScriptRoot -Parent
$testRoot = Join-Path $sourceRoot ('.cache/sp-setup-' + [Guid]::NewGuid().ToString('N').Substring(0, 12))
$global:setupTestSecretMaps = @{}
$global:setupTestSecretWrites = 0
$global:setupTestDockerCalls = @()
$global:setupTestOldVolume = $false
function Assert-Setup($condition, $message) { if (!$condition) { throw $message } }
function Test-Path {
    param([Parameter(Position=0)][string]$Path, [string]$LiteralPath, [string]$PathType)
    $probe = if ($LiteralPath) { $LiteralPath } else { $Path }
    if ($probe -match 'smartpark-setup-test-(User|Parking|Reservation|Payment|Notification)[/\\]secrets.json$') { return $global:setupTestSecretMaps.ContainsKey($matches[1]) }
    Microsoft.PowerShell.Management\Test-Path @PSBoundParameters
}
function Get-Content {
    param([Parameter(Position=0)][string]$Path, [string]$LiteralPath, [switch]$Raw, [string]$Encoding)
    $probe = if ($LiteralPath) { $LiteralPath } else { $Path }
    if ($probe -match 'smartpark-setup-test-(User|Parking|Reservation|Payment|Notification)[/\\]secrets.json$') { return ($global:setupTestSecretMaps[$matches[1]] | ConvertTo-Json) }
    Microsoft.PowerShell.Management\Get-Content @PSBoundParameters
}
function dotnet {
    if ($args[0] -eq 'run') {
        $global:runnerEnvironment = @{}
        foreach ($entry in [Environment]::GetEnvironmentVariables('Process').GetEnumerator()) { $global:runnerEnvironment[$entry.Key] = $entry.Value }
        if (($args -join ' ') -notmatch 'UserService.API') {
            $childScript = '@([Environment]::GetEnvironmentVariables().Keys | Where-Object { $_ -match "(?i)(JWT.*(PRIVATE|SIGNING|SECRET)|USER.?OPERATIONS.*PRIVATE|PARKING.?HISTORY.*PRIVATE)" }).Count'
            $childCount = & (Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe') -NoProfile -EncodedCommand ([Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($childScript)))
            Assert-Setup ($childCount -eq 0) 'A real consumer child inherited signing variables.'
        }
        $global:LASTEXITCODE = 0
        return
    }
    if ($args[0] -eq '--version') { $global:LASTEXITCODE = 0; return '10.0.302' }
    if ($args[0] -eq 'user-secrets') {
        $project = $args[[Array]::IndexOf($args, '--project') + 1]
        $service = if ($project -match 'SmartParking\.NotificationAuditService\.API$') { 'Notification' }
            else { @('User','Facility','Operation','Payment') | Where-Object { $project -match "${_}Service(\.API)?$" } }
        if ($service -eq 'Facility') { $service = 'Parking' }
        if ($service -eq 'Operation') { $service = 'Reservation' }
        if (!$global:setupTestSecretMaps.ContainsKey($service)) { $global:setupTestSecretMaps[$service] = @{} }
        if ($args[1] -eq 'remove') {
            $null = $global:setupTestSecretMaps[$service].Remove($args[2])
            $global:setupTestSecretWrites++
        } else {
            $values = ($input | Out-String | ConvertFrom-Json)
            foreach ($entry in $values.PSObject.Properties) { $global:setupTestSecretMaps[$service][$entry.Name] = $entry.Value }
            $global:setupTestSecretWrites++
        }
    }
    $global:LASTEXITCODE = 0
}
function cmd.exe {
    if ($args[0] -ne '/c' -or $args[1] -notmatch '^dotnet user-secrets set --project "([^"]+)" < "([^"]+)"$') {
        throw 'Unexpected cmd.exe invocation in the setup fixture.'
    }
    $projectPath = $Matches[1]
    $inputPath = $Matches[2]
    [IO.File]::ReadAllText($inputPath) | dotnet user-secrets set --project $projectPath
}
function docker {
    $global:setupTestDockerCalls += ,@($args)
    $global:LASTEXITCODE = 0
    if ($args[0] -eq 'volume' -and $global:setupTestOldVolume) { return 'existing-test-volume' }
}
function New-Fixture($name) {
    $fixture = Join-Path $testRoot $name
    foreach ($directory in @('scripts','FE')) { New-Item -ItemType Directory -Force -Path (Join-Path $fixture $directory) | Out-Null }
    foreach ($file in @('setup.ps1','.env.example','scripts/load-env.ps1','scripts/jwt-environment.ps1','scripts/run-schema-service.ps1','scripts/assistant-defaults.ps1','scripts/assistant-env.ps1')) { Copy-Item -LiteralPath (Join-Path $sourceRoot $file) -Destination (Join-Path $fixture $file) }
    Copy-Item -LiteralPath (Join-Path $sourceRoot 'FE/.env.example') -Destination (Join-Path $fixture 'FE/.env.example')
    foreach ($service in @('User','Parking','Reservation','Payment','Notification')) {
        if ($service -eq 'Notification') {
            $project = Join-Path $fixture "src/Services/NotificationAuditService/SmartParking.NotificationAuditService.API"
            [IO.Directory]::CreateDirectory($project) | Out-Null
            [IO.File]::WriteAllText((Join-Path $project "SmartParking.NotificationAuditService.API.csproj"), "<Project><PropertyGroup><UserSecretsId>smartpark-setup-test-$service</UserSecretsId></PropertyGroup></Project>")
        } else {
            $projectService = switch ($service) { 'Parking' { 'Facility' } 'Reservation' { 'Operation' } default { $service } }
            $project = Join-Path $fixture "src/Services/${projectService}Service/SmartParking.${projectService}Service.API"
            New-Item -ItemType Directory -Force -Path $project | Out-Null
            [IO.File]::WriteAllText((Join-Path $project "SmartParking.${projectService}Service.API.csproj"), "<Project><PropertyGroup><UserSecretsId>smartpark-setup-test-$service</UserSecretsId></PropertyGroup></Project>")
        }
    }
    return $fixture
}
function Invoke-Fixture($fixture, $extra = @{}) {
    $log = (& (Join-Path $fixture 'setup.ps1') -SkipDatabase -SkipRestore -NonInteractive @extra *>&1 | Out-String)
    Assert-Setup ($log -notmatch 'review-team-password|review-team-service-key|Review@123|synthetic-cloud-') 'Credential leaked into setup output.'
}
function Expect-Failure($action, $pattern) {
    $failed = $false
    try { & $action } catch { $failed = $_.Exception.Message -match $pattern }
    Assert-Setup $failed "Expected failure: $pattern"
}
$local = New-Fixture 'local'
Invoke-Fixture $local
$localBytes = [IO.File]::ReadAllBytes((Join-Path $local '.env'))
$localSettings = & (Join-Path $local 'scripts/load-env.ps1') -EnvPath (Join-Path $local '.env') -NoExport
foreach ($pair in @{ Username='USER'; Password='PASSWORD'; VirtualHost='VHOST'; Port='PORT' }.GetEnumerator()) {
    Assert-Setup ($global:setupTestSecretMaps['User']["SMARTPARK_RABBITMQ_$($pair.Value)"] -ceq $localSettings["SMARTPARK_RABBITMQ_$($pair.Value)"]) 'Shared broker setting was not mapped to host configuration.'
}
Assert-Setup ($global:setupTestSecretMaps['User']['SMARTPARK_RABBITMQ_HOST'] -eq '127.0.0.1') 'Host broker address must be loopback.'
Assert-Setup (!$global:setupTestSecretMaps['User'].ContainsKey('Messaging:OutboxDeliveryEnabled')) 'Retired delivery flag synchronized.'
Assert-Setup ($global:setupTestSecretMaps['User']['Cors:AllowedOrigins'] -eq $localSettings['SMARTPARK_USER_CORS_ORIGINS']) 'CORS origins were not mapped.'
$writes = $global:setupTestSecretWrites
Invoke-Fixture $local
Assert-Setup ([Convert]::ToBase64String($localBytes) -eq [Convert]::ToBase64String([IO.File]::ReadAllBytes((Join-Path $local '.env')))) 'Rerun changed .env.'
Assert-Setup ($global:setupTestSecretWrites -eq $writes) 'Rerun rewrote existing secrets.'
$key = $global:setupTestSecretMaps['User']['Services:Key']
Assert-Setup ($key -eq $global:setupTestSecretMaps['Parking']['Services:Key'] -and $key -eq $global:setupTestSecretMaps['Reservation']['Services:Key'] -and $key -eq $global:setupTestSecretMaps['Payment']['Services:Key']) 'Local service keys differ.'
Assert-Setup ($global:setupTestSecretMaps['Parking']['ConnectionStrings:Parking'] -match 'Database=smartpark_facility;Username=smartpark_facility;') 'Facility database mapping differs from compose.'
Assert-Setup ($global:setupTestSecretMaps['Reservation']['ConnectionStrings:Reservation'] -match 'Database=smartpark_operations;Username=smartpark_operations;') 'Operations database mapping differs from compose.'
Assert-Setup ($global:setupTestSecretMaps['Notification']['ConnectionStrings:NotificationAudit'] -eq $global:setupTestSecretMaps['Notification']['ConnectionStrings:Notification']) 'Notification connection alias was not preserved.'
$global:setupTestSecretMaps = @{}
$teamFile = Join-Path $testRoot 'team-private.env'
[IO.File]::WriteAllText($teamFile, "SMARTPARK_DEV_PASSWORD=review-team-password`nSMARTPARK_SERVICE_KEY=review-team-service-key-at-least-32-characters`nSMARTPARK_ADMIN_PASSWORD=Review@123`nVITE_MAPTILER_API_KEY=review-map-key`nSMARTPARK_SERVICE_PARKING_URL=http://parking.example.test:5045/`n")
$teamA = New-Fixture 'team-a'
Invoke-Fixture $teamA @{CredentialMode='Team'; TeamEnvPath=$teamFile}
$teamKey = $global:setupTestSecretMaps['User']['Services:Key']
Assert-Setup ($global:setupTestSecretMaps['User']['Services:Parking'] -eq 'http://parking.example.test:5045/') 'Team URL not mapped.'
$previousKey = $env:SMARTPARK_SERVICE_KEY
$env:SMARTPARK_SERVICE_KEY = 'no-export-sentinel'
$null = & (Join-Path $teamA 'scripts/load-env.ps1') -EnvPath $teamFile -NoExport
Assert-Setup ($env:SMARTPARK_SERVICE_KEY -ceq 'no-export-sentinel') 'NoExport mutated process environment.'
$env:SMARTPARK_SERVICE_KEY = $previousKey
Assert-Setup ((& (Join-Path $teamA 'scripts/load-env.ps1') -EnvPath (Join-Path $teamA 'FE/.env') -NoExport)['VITE_MAPTILER_API_KEY'] -eq 'review-map-key') 'Map key missing.'
$global:setupTestSecretMaps = @{}
$teamB = New-Fixture 'team-b'
Invoke-Fixture $teamB @{CredentialMode='Team'; TeamEnvPath=$teamFile}
Assert-Setup ($global:setupTestSecretMaps['User']['Services:Key'] -eq $teamKey) 'Team baseline differs across machines.'
$before = [IO.File]::ReadAllText((Join-Path $teamB '.env'))
[IO.File]::WriteAllText($teamFile, ([IO.File]::ReadAllText($teamFile).Replace('Review@123','Changed@123')))
Expect-Failure { Invoke-Fixture $teamB @{CredentialMode='Team'; TeamEnvPath=$teamFile} } 'Team/local conflict'
Assert-Setup ([IO.File]::ReadAllText((Join-Path $teamB '.env')) -ceq $before) 'Conflict mutated .env.'
$global:setupTestSecretMaps['Parking']['Services:Key'] = 'different-service-key-at-least-32-characters'
Invoke-Fixture $teamB
Assert-Setup ($global:setupTestSecretMaps['Parking']['Services:Key'] -ceq $teamKey) 'Services:Key was not synced from .env.'
Invoke-Fixture $teamB @{SkipUserSecrets=$true}
$global:setupTestSecretMaps['User']['Services:Parking'] = 'http://old-parking.example.test/'
Invoke-Fixture $teamB
Assert-Setup ($global:setupTestSecretMaps['User']['Services:Parking'] -ceq 'http://parking.example.test:5045/') 'Services:Parking URL was not synced from .env.'
Invoke-Fixture $teamB @{SkipUserSecrets=$true; SkipSonarQube=$true}
$global:setupTestSecretMaps['User']['DevelopmentAdmin:Password'] = 'Different@Admin1'
$global:setupTestSecretMaps['User']['Jwt:PrivateKeyPem'] = 'stale-jwt-key-material'
$global:setupTestSecretMaps['User']['Otp:Smtp:Username'] = 'stale-smtp-user'
Invoke-Fixture $teamB
Assert-Setup ($global:setupTestSecretMaps['User']['DevelopmentAdmin:Password'] -ceq 'Review@123') 'Admin password was not synced from .env.'
Assert-Setup (!$global:setupTestSecretMaps['User'].ContainsKey('Jwt:PrivateKeyPem')) 'Jwt:PrivateKeyPem was not removed when absent from .env.'
Assert-Setup (!$global:setupTestSecretMaps['User'].ContainsKey('Otp:Smtp:Username')) 'Otp:Smtp:Username was not removed when absent from .env.'
$invalidPort = New-Fixture 'invalid-port'
$invalidTemplate = Join-Path $invalidPort '.env.example'
[IO.File]::WriteAllText($invalidTemplate, ([IO.File]::ReadAllText($invalidTemplate).Replace('SMARTPARK_DB_IOT_PORT=5446','SMARTPARK_DB_IOT_PORT=99999')))
Expect-Failure { Invoke-Fixture $invalidPort @{SkipUserSecrets=$true} } 'Invalid port'
Assert-Setup (!(Test-Path -LiteralPath (Join-Path $invalidPort '.env'))) 'Invalid port created .env.'
$fresh = New-Fixture 'invalid-team'
Expect-Failure { Invoke-Fixture $fresh @{CredentialMode='Team'} } 'requires -TeamEnvPath'
Assert-Setup (!(Test-Path -LiteralPath (Join-Path $fresh '.env'))) 'Invalid mode created .env.'
$global:setupTestSecretMaps = @{}
$global:setupTestOldVolume = $true
$freshVolume = New-Fixture 'old-volume'
Expect-Failure { & (Join-Path $freshVolume 'setup.ps1') -SkipRestore -NonInteractive } 'Existing database volumes found'
Assert-Setup (!(Test-Path -LiteralPath (Join-Path $freshVolume '.env'))) 'Old-volume failure wrote .env.'
$global:setupTestOldVolume = $false
$assistantFixture = New-Fixture 'assistant-integration'
Copy-Item -LiteralPath (Join-Path $local '.env') -Destination (Join-Path $assistantFixture '.env')
[IO.File]::AppendAllText((Join-Path $assistantFixture '.env'), "`nAssistant__Jwt__PublicKeyFile=existing-fixture.pem`n")
$assistantBefore = [IO.File]::ReadAllText((Join-Path $assistantFixture '.env'))
New-Item -ItemType Directory -Force -Path (Join-Path $assistantFixture 'scripts/messaging') | Out-Null
[IO.File]::WriteAllText((Join-Path $assistantFixture 'scripts/messaging/provision-profile-audit-topology.ps1'), @'
param($ManagementUri, $Credential, $VirtualHost)
$global:setupTestAssistantSteps += 'broker'
'@)
[IO.File]::WriteAllText((Join-Path $assistantFixture 'scripts/apply-workflow-migrations.ps1'), @'
param($Service, $SchemaRoot, $EnvPath)
$global:setupTestAssistantSteps += "schema-$Service"
if ($Service -eq 'Iot' -and $global:setupTestFailIotMigration) { throw 'Fixture Iot migration failed.' }
'@)
[IO.File]::WriteAllText((Join-Path $assistantFixture 'scripts/setup-assistant-docker.ps1'), @'
param($EnvPath, [switch]$ValidateOnly, [switch]$Initialize, [switch]$UseExistingSigningKey)
if ($Initialize) {
    $global:setupTestAssistantSteps += $(if ($UseExistingSigningKey) { 'initialize-existing' } else { 'initialize-new' })
    [IO.File]::AppendAllText($EnvPath, "`nAssistant__Management__KeyDirectory=fixture-keyring`n")
    if (!$UseExistingSigningKey) {
        [IO.File]::WriteAllText((Join-Path (Split-Path $EnvPath -Parent) 'new-fixture.pem'), 'synthetic-fresh-signing-material')
        [IO.File]::AppendAllText($EnvPath, "SMARTPARK_JWT_PRIVATE_KEY_FILE=new-fixture.pem`nSMARTPARK_JWT_PRIVATE_KEY_PEM_BASE64=`n")
    }
} elseif ($ValidateOnly) {
    $global:setupTestAssistantSteps += 'preflight'
    if ($global:setupTestAssistantReject) { throw 'Fixture Assistant preflight rejected.' }
} else {
    $global:setupTestAssistantSteps += 'assistant'
    if (!$EnvPath -or !(Test-Path -LiteralPath $EnvPath)) { throw 'Missing setup environment path.' }
}
'@)
$global:setupTestAssistantSteps = @()
$global:setupTestAssistantReject = $true
$dockerBefore = $global:setupTestDockerCalls.Count
Expect-Failure { & (Join-Path $assistantFixture 'setup.ps1') -WithAssistant -SkipRestore -SkipSonarQube -SkipUserSecrets -NonInteractive } 'Fixture Assistant preflight rejected'
Assert-Setup ($global:setupTestDockerCalls.Count -eq $dockerBefore) 'Assistant preflight failed after Docker provisioning.'
Assert-Setup ([IO.File]::ReadAllText((Join-Path $assistantFixture '.env')) -ceq $assistantBefore) 'Failed Assistant preflight changed configuration.'
$global:setupTestAssistantReject = $false
$global:setupTestAssistantSteps = @()
& (Join-Path $assistantFixture 'setup.ps1') -WithAssistant -SkipRestore -SkipSonarQube -SkipUserSecrets -NonInteractive
$expectedSteps = @('preflight','broker','schema-User','schema-Parking','schema-Reservation','schema-Payment','schema-Notification','schema-Iot','assistant')
Assert-Setup (($global:setupTestAssistantSteps -join '|') -ceq ($expectedSteps -join '|')) 'Assistant setup must preflight before provisioning and start after schema verification.'
Assert-Setup ([IO.File]::ReadAllText((Join-Path $assistantFixture '.env')) -ceq $assistantBefore) 'Assistant setup replaced an existing .env.'
Expect-Failure { & (Join-Path $assistantFixture 'setup.ps1') -WithAssistant -SkipDatabase } 'cannot be combined'
Expect-Failure { & (Join-Path $assistantFixture 'setup.ps1') -WithAssistant -RecreateDb } 'cannot be combined'
$resetMarker = Join-Path $assistantFixture 'FE/.cache/db-reset-id'
Assert-Setup (!(Test-Path -LiteralPath $resetMarker)) 'Normal setup published a database reset.'
$resetOptions = @{ RecreateDb = $true; SkipRestore = $true; SkipSonarQube = $true; SkipUserSecrets = $true; NonInteractive = $true }
& (Join-Path $assistantFixture 'setup.ps1') @resetOptions
$firstResetId = [IO.File]::ReadAllText($resetMarker)
Assert-Setup ($firstResetId -cmatch '^[0-9a-f]{32}$') 'Database reset did not publish a valid marker.'
$global:setupTestFailIotMigration = $true
Expect-Failure { & (Join-Path $assistantFixture 'setup.ps1') @resetOptions } 'Fixture Iot migration failed'
$global:setupTestFailIotMigration = $false
Assert-Setup ([IO.File]::ReadAllText($resetMarker) -ceq $firstResetId) 'Failed database reset changed the marker.'
& (Join-Path $assistantFixture 'setup.ps1') @resetOptions
Assert-Setup ([IO.File]::ReadAllText($resetMarker) -cne $firstResetId) 'Repeated database reset reused the marker.'
[IO.File]::AppendAllText((Join-Path $assistantFixture '.env'), "`nSMARTPARK_ASSISTANT_DOCKER_ENABLED=true`n")
$global:setupTestAssistantSteps = @()
& (Join-Path $assistantFixture 'setup.ps1') -SkipRestore -SkipSonarQube -SkipUserSecrets -NonInteractive
Assert-Setup (($global:setupTestAssistantSteps -join '|') -ceq ($expectedSteps -join '|')) 'Configured Assistant was not included in normal setup.'
# A full first setup copies the template and prepares missing local material before preflight.
foreach ($mode in @('fresh', 'existing-signer')) {
    $bootstrap = New-Fixture ('assistant-bootstrap-' + $mode)
    foreach ($file in @('scripts/setup-assistant-docker.ps1','scripts/apply-workflow-migrations.ps1','scripts/messaging/provision-profile-audit-topology.ps1')) {
        $destination = Join-Path $bootstrap $file
        [IO.Directory]::CreateDirectory((Split-Path $destination -Parent)) | Out-Null
        Copy-Item -LiteralPath (Join-Path $assistantFixture $file) -Destination $destination
    }
    if ($mode -eq 'existing-signer') {
        Copy-Item -LiteralPath (Join-Path $local '.env') -Destination (Join-Path $bootstrap '.env')
        [IO.File]::AppendAllText((Join-Path $bootstrap '.env'), "`nSMARTPARK_JWT_PRIVATE_KEY_FILE=synthetic-existing-signer.pem`n")
        [IO.File]::WriteAllText((Join-Path $bootstrap 'synthetic-existing-signer.pem'), 'synthetic-original-signing-material')
    }
    $global:setupTestAssistantSteps = @()
    & (Join-Path $bootstrap 'setup.ps1') -SkipRestore -SkipSonarQube -NonInteractive | Out-Null
    $initialStep = if ($mode -eq 'fresh') { 'initialize-new' } else { 'initialize-existing' }
    Assert-Setup (($global:setupTestAssistantSteps -join '|') -ceq ((@($initialStep) + $expectedSteps) -join '|')) 'Assistant bootstrap did not preserve the initialization/preflight/schema/start order.'
    $bootstrapSettings = & (Join-Path $bootstrap 'scripts/load-env.ps1') -EnvPath (Join-Path $bootstrap '.env') -NoExport
    Assert-Setup ($bootstrapSettings['Assistant__Faq__Pipeline'] -ceq 'llm') 'Full setup did not supply the default LLM pipeline.'
    $expectedSigner = if ($mode -eq 'fresh') { 'synthetic-fresh-signing-material' } else { 'synthetic-original-signing-material' }
    Assert-Setup ($global:setupTestSecretMaps['User']['Jwt:PrivateKeyPem'] -ceq $expectedSigner) 'Full setup secrets used a stale pre-initialization signing snapshot.'
    foreach ($consumer in @('Parking','Reservation','Payment','Notification')) {
        Assert-Setup (!$global:setupTestSecretMaps[$consumer].ContainsKey('Jwt:PrivateKeyPem')) 'Assistant bootstrap sent private signing material to a consumer.'
    }
    $bootstrapHash = (Get-FileHash -LiteralPath (Join-Path $bootstrap '.env')).Hash
    $global:setupTestAssistantSteps = @()
    & (Join-Path $bootstrap 'setup.ps1') -SkipRestore -SkipSonarQube -NonInteractive | Out-Null
    Assert-Setup (($global:setupTestAssistantSteps -join '|') -ceq ($expectedSteps -join '|')) 'Full setup initialized protected material again.'
    Assert-Setup ((Get-FileHash -LiteralPath (Join-Path $bootstrap '.env')).Hash -ceq $bootstrapHash) 'Full setup rerun changed the env file.'
}
# Process-only signing must not be hidden by the normal loader's secret clearing.
$processBootstrap = New-Fixture 'assistant-bootstrap-process-only'
foreach ($file in @('scripts/setup-assistant-docker.ps1','scripts/apply-workflow-migrations.ps1','scripts/messaging/provision-profile-audit-topology.ps1')) {
    $destination = Join-Path $processBootstrap $file
    [IO.Directory]::CreateDirectory((Split-Path $destination -Parent)) | Out-Null
    Copy-Item -LiteralPath (Join-Path $assistantFixture $file) -Destination $destination
}
$env:Jwt__PrivateKeyPem = 'synthetic-process-only-signing'
$global:setupTestAssistantSteps = @()
try {
    Expect-Failure { & (Join-Path $processBootstrap 'setup.ps1') -SkipRestore -SkipSonarQube -SkipUserSecrets -NonInteractive | Out-Null } 'Existing process JWT signing configuration'
    Assert-Setup (!$global:setupTestAssistantSteps.Count -and !(Test-Path -LiteralPath (Join-Path $processBootstrap 'new-fixture.pem'))) 'Process-only signing was replaced during bootstrap.'
} finally { Remove-Item Env:Jwt__PrivateKeyPem -ErrorAction SilentlyContinue }
Write-Output 'PASS: full setup fresh/existing signer bootstrap, default LLM, schema order and unchanged rerun (synthetic initializer/CLI).'
& {
    $runner = Join-Path $assistantFixture 'scripts/run-app-service.ps1'
    Copy-Item -LiteralPath (Join-Path $sourceRoot 'scripts/run-app-service.ps1') -Destination $runner
    Copy-Item -LiteralPath (Join-Path $sourceRoot 'scripts/operations-tls.ps1') -Destination (Join-Path $assistantFixture 'scripts/operations-tls.ps1')
    Copy-Item -LiteralPath (Join-Path $sourceRoot 'scripts/reservation-key-mounts.ps1') -Destination (Join-Path $assistantFixture 'scripts/reservation-key-mounts.ps1')
    Copy-Item -LiteralPath (Join-Path $sourceRoot 'scripts/parking-history-key-mounts.ps1') -Destination (Join-Path $assistantFixture 'scripts/parking-history-key-mounts.ps1')
    Copy-Item -LiteralPath (Join-Path $sourceRoot 'compose.app.yml') -Destination $assistantFixture
    $global:setupTestAssistantSteps = @()
    $global:setupTestFrontendUrl = ''
    $global:setupTestFrontendRunning = $true
    $global:setupTestAssistantHealthy = $true
    function docker {
        $global:LASTEXITCODE = 0
        if ($args[0] -eq 'ps') {
            if ($args -contains 'label=com.docker.compose.service=frontend') {
                if ($global:setupTestFrontendRunning) { return 'frontend-container' }
            } elseif ($global:setupTestAssistantHealthy) { return 'assistant-container' }
            return
        }
        if ($args[0] -eq 'port') { return '127.0.0.1:6076' }
        if ($args -contains 'up') {
            Assert-Setup ($args -contains '--no-build') 'App runner did not preserve NoBuild.'
            Assert-Setup ($env:COMPOSE_REMOVE_ORPHANS -ceq 'false') 'App runner could remove Assistant as an orphan.'
            if ($global:setupTestRefreshOnly) {
                Assert-Setup ($args[-1] -ceq 'frontend' -and $args -notcontains 'user-service') 'Assistant refreshed another app service.'
            }
            $global:setupTestAssistantSteps += 'app'
            $global:setupTestFrontendUrl = $env:VITE_ASSISTANT_API_BASE_URL
        }
        if ($args[0] -eq 'compose' -and $args -contains 'ps') { return '{"State":"running","Health":"healthy"}' }
    }
    $previousUrl = $env:VITE_ASSISTANT_API_BASE_URL
    $previousRemoveOrphans = $env:COMPOSE_REMOVE_ORPHANS
    try {
        $env:COMPOSE_REMOVE_ORPHANS = 'true'
        $env:VITE_ASSISTANT_API_BASE_URL = 'https://localhost:5075'
        & $runner -Service All -NoBuild -NoLogWindow
        Assert-Setup (($global:setupTestAssistantSteps -join '|') -ceq 'assistant|app') 'All did not start Assistant before the app stack.'
        Assert-Setup ($global:setupTestFrontendUrl -ceq 'http://localhost:6076') 'Docker frontend did not receive the published Assistant port.'
        Assert-Setup ($env:VITE_ASSISTANT_API_BASE_URL -ceq 'https://localhost:5075') 'App runner changed the caller frontend configuration.'
        Assert-Setup ($env:COMPOSE_REMOVE_ORPHANS -ceq 'true') 'App runner changed the caller Compose configuration.'
        $global:setupTestAssistantSteps = @()
        $global:setupTestRefreshOnly = $true
        & $runner -Service Assistant -NoBuild -NoLogWindow
        Assert-Setup (($global:setupTestAssistantSteps -join '|') -ceq 'assistant|app') 'Assistant did not refresh the running Docker frontend.'
        $global:setupTestAssistantSteps = @()
        $global:setupTestFrontendRunning = $false
        & $runner -Service Assistant -NoBuild -NoLogWindow
        Assert-Setup (($global:setupTestAssistantSteps -join '|') -ceq 'assistant') 'Assistant started a previously stopped frontend.'
        $global:setupTestAssistantHealthy = $false
        Expect-Failure { & $runner -Service Frontend -NoBuild -NoLogWindow } 'Docker Assistant is enabled but has no healthy container'
    } finally {
        $env:VITE_ASSISTANT_API_BASE_URL = $previousUrl
        $env:COMPOSE_REMOVE_ORPHANS = $previousRemoveOrphans
    }
}
Write-Output 'PASS: local reuse, idempotence, shared Team baseline, remote URL, MapTiler import, secrets sync/overwrite/removal, skip-secrets and old-volume protection.'
. (Join-Path $sourceRoot 'scripts/jwt-environment.ps1')
$global:setupTestOldVolume = $false
$jwtFixture = New-Fixture 'jwt'
Invoke-Fixture $jwtFixture
Assert-Setup (!$global:setupTestSecretMaps['User'].ContainsKey('Jwt:PrivateKeyPemBase64')) 'Placeholder synchronized as a private key.'
$jwtEnv = Join-Path $jwtFixture '.env'
[IO.File]::AppendAllText($jwtEnv, "`nSMARTPARK_JWT_PRIVATE_KEY_PEM_BASE64=synthetic-signing-sentinel`nSMARTPARK_SERVICE_USER_URL=http://localhost:6035/`nSMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH=.cache/fixture-user-operations-private.pem`nSMARTPARK_USER_OPERATIONS_PUBLIC_KEY_PATH=.cache/fixture-user-operations-public.pem`nParkingHistoryIntegration__Enabled=true`n")
$global:setupTestSecretMaps['User']['ParkingHistoryIntegration:Enabled'] = 'true'
$global:setupTestSecretMaps['User']['ParkingHistoryIntegration:UserServicePrivateKeyPem'] = 'stale-history-private-sentinel'
$global:setupTestSecretMaps['Reservation']['ParkingHistoryIntegration:Enabled'] = 'true'
$global:setupTestSecretMaps['Reservation']['ParkingHistoryIntegration:UserServicePrivateKeyPem'] = 'stale-history-private-sentinel'
Invoke-Fixture $jwtFixture
Assert-Setup ($global:setupTestSecretMaps['User']['Jwt:PrivateKeyPemBase64'] -eq 'synthetic-signing-sentinel') 'Issuer secret mapping missing.'
Assert-Setup ($global:setupTestSecretMaps['User']['ParkingHistoryIntegration:UserServicePrivateKeyPath'] -eq (Join-Path $jwtFixture '.cache/fixture-user-operations-private.pem')) 'UserService history private-key path mapping missing.'
Assert-Setup ($global:setupTestSecretMaps['Reservation']['ParkingHistoryIntegration:UserServicePublicKeyPath'] -eq (Join-Path $jwtFixture '.cache/fixture-user-operations-public.pem')) 'OperationService history public-key path mapping missing.'
Assert-Setup (!$global:setupTestSecretMaps['User'].ContainsKey('ParkingHistoryIntegration:Enabled') -and !$global:setupTestSecretMaps['Reservation'].ContainsKey('ParkingHistoryIntegration:Enabled')) 'Retired history enable flag remained in user-secrets.'
Assert-Setup ($global:setupTestSecretMaps['User']['ParkingHistoryIntegration:UserServicePrivateKeyPem'] -eq 'stale-history-private-sentinel') 'UserService inline history signing configuration was not preserved.'
Assert-Setup (!$global:setupTestSecretMaps['Reservation'].ContainsKey('ParkingHistoryIntegration:UserServicePrivateKeyPem')) 'History private key remained in OperationService user-secrets.'
Assert-Setup (!$global:setupTestSecretMaps['Reservation'].ContainsKey('ParkingHistoryIntegration:UserServicePrivateKeyPath')) 'History private-key path leaked to OperationService.'
foreach ($consumer in @('Parking','Reservation','Payment')) {
    Assert-Setup (@($global:setupTestSecretMaps[$consumer].Keys | Where-Object { Test-JwtSigningSecretName $_ }).Count -eq 0) 'Consumer user-secrets contain signing material.'
    Assert-Setup ($global:setupTestSecretMaps[$consumer]['JwtValidation:JwksUri'] -eq 'http://localhost:6035/.well-known/jwks.json') 'Consumer trust URL incorrect.'
}
foreach ($service in @('Facility','Parking','Operation','Reservation','Payment','User')) {
    $env:ASPNETCORE_Jwt__PrivateKeyPem = 'inherited-sentinel'
    $env:DOTNET_Jwt__PrivateKeyPemBase64 = 'inherited-sentinel'
    $env:Jwt__PrivateKeyPem = 'inherited-sentinel'
    $env:SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PEM = 'history-private-sentinel'
    $env:ASPNETCORE_ParkingHistoryIntegration__UserServicePublicKeyPem = 'history-public-sentinel'
    & (Join-Path $jwtFixture 'scripts/run-schema-service.ps1') -Service $service
    if ($service -eq 'User') {
        Assert-Setup ($global:runnerEnvironment['Jwt__PrivateKeyPemBase64'] -eq 'synthetic-signing-sentinel') 'User runner signing mapping missing.'
        Assert-Setup ($global:runnerEnvironment['ParkingHistoryIntegration__UserServicePrivateKeyPath'] -eq (Join-Path $jwtFixture '.cache/fixture-user-operations-private.pem')) 'User runner history signing path missing.'
    } else {
        Assert-Setup (@($global:runnerEnvironment.Keys | Where-Object { Test-JwtSigningSecretName $_ }).Count -eq 0) 'Consumer inherited signing material.'
        Assert-Setup ($global:runnerEnvironment['JwtValidation__JwksUri'] -eq 'http://localhost:6035/.well-known/jwks.json') 'Host trust URL incorrect.'
        Assert-Setup (!$global:runnerEnvironment.ContainsKey('ParkingHistoryIntegration__UserServicePrivateKeyPath')) 'History signing path reached a consumer host.'
    }
    if ($service -in @('Operation','Reservation')) {
        Assert-Setup ($global:runnerEnvironment['ParkingHistoryIntegration__UserServicePublicKeyPath'] -eq (Join-Path $jwtFixture '.cache/fixture-user-operations-public.pem')) 'Operation runner history verification path missing.'
    } elseif ($service -ne 'User') {
        Assert-Setup (!$global:runnerEnvironment.ContainsKey('ParkingHistoryIntegration__UserServicePublicKeyPath')) 'History verification path reached an unrelated host.'
    }
    Assert-Setup (!$global:runnerEnvironment.ContainsKey('SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PEM') -and !$global:runnerEnvironment.ContainsKey('ASPNETCORE_ParkingHistoryIntegration__UserServicePublicKeyPem')) 'Inherited history key material reached a host process.'
    Assert-Setup ($env:SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PEM -ceq 'history-private-sentinel' -and $env:ASPNETCORE_ParkingHistoryIntegration__UserServicePublicKeyPem -ceq 'history-public-sentinel') 'Host runner did not restore inherited history environment.'
    Clear-JwtSigningEnvironment
}
$env:Jwt__PrivateKeyPem = 'inherited-sentinel'
$env:ParkingHistoryIntegration__UserServicePrivateKeyPem = 'history-private-sentinel'
$env:ASPNETCORE_ParkingHistoryIntegration__UserServicePrivateKeyPath = 'history-path-sentinel'
$env:ParkingHistoryIntegration__UserServicePublicKeyPath = 'history-public-path-sentinel'
$env:SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH = 'history-raw-path-sentinel'
$env:ParkingHistoryIntegration__Enabled = 'true'
$null = & (Join-Path $jwtFixture 'scripts/load-env.ps1') -EnvPath $jwtEnv
Assert-Setup ((Get-JwtSigningEnvironment).Count -eq 0) 'Default loader retained private signing settings.'
Assert-Setup (!$env:ParkingHistoryIntegration__Enabled) 'Default loader retained the retired history flag.'
Assert-Setup (!$env:ParkingHistoryIntegration__UserServicePrivateKeyPem) 'Default loader retained an inherited history private PEM.'
Assert-Setup (!$env:ASPNETCORE_ParkingHistoryIntegration__UserServicePrivateKeyPath) 'Default loader retained an inherited history private path.'
Assert-Setup (!$env:ParkingHistoryIntegration__UserServicePublicKeyPath) 'Default loader retained an inherited history public path.'
Assert-Setup (!$env:SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH) 'Default loader retained a raw history private path.'
# Exercise the interactive branch in a scratch copy even when CI stdin is redirected.
$fixtureSetup = Join-Path $jwtFixture 'setup.ps1'
$fixtureSource = [IO.File]::ReadAllText($fixtureSetup).Replace('-and -not [Console]::IsInputRedirected', '')
[IO.File]::WriteAllText($fixtureSetup, $fixtureSource, [Text.UTF8Encoding]::new($true))
function Read-Host { return $global:fixtureChoice }
foreach ($choice in @('', 'K', 'A', 'O')) {
    $global:fixtureChoice = $choice
    $beforeChoice = [IO.File]::ReadAllText($jwtEnv)
    try { & $fixtureSetup -SkipDatabase -SkipRestore | Out-Null } catch { if ($choice -ne 'A') { throw } }
    if ($choice -eq 'O') {
        Assert-Setup ([IO.File]::ReadAllText((Join-Path $jwtFixture '.env.bak')) -ceq $beforeChoice) 'Overwrite backup incorrect.'
        Assert-Setup ([IO.File]::ReadAllText($jwtEnv) -notmatch 'synthetic-signing-sentinel') 'Overwrite did not regenerate template.'
    } else { Assert-Setup ([IO.File]::ReadAllText($jwtEnv) -ceq $beforeChoice) 'Keep/Abort altered environment file.' }
}
Write-Output 'PASS: JWT placeholder, scoped secrets, inherited aliases, host service aliases, public trust, Keep/Enter/Abort/Overwrite backup.'

# Explicit empty ASP.NET override must reach all supported User launch paths.
$operatorFixture = New-Fixture 'operator-bootstrap'
Invoke-Fixture $operatorFixture
$operatorEnv = Join-Path $operatorFixture '.env'
$operatorSettings = & (Join-Path $operatorFixture 'scripts/load-env.ps1') -EnvPath $operatorEnv -NoExport
$originalOperator = $operatorSettings['SMARTPARK_OPERATOR_EMAIL']
Assert-Setup ($global:setupTestSecretMaps['User']['DevelopmentOperator:Email'] -ceq $originalOperator) 'Absent Operator override changed bootstrap default.'
[IO.File]::AppendAllText($operatorEnv, "`nDevelopmentOperator__Email=`n")
Invoke-Fixture $operatorFixture
$operatorSettings = & (Join-Path $operatorFixture 'scripts/load-env.ps1') -EnvPath $operatorEnv -NoExport
Assert-Setup ($operatorSettings.ContainsKey('DevelopmentOperator__Email') -and $operatorSettings['DevelopmentOperator__Email'] -ceq '') 'Loader lost explicit empty Operator override.'
Assert-Setup ($global:setupTestSecretMaps['User']['DevelopmentOperator:Email'] -ceq '') 'Setup did not preserve explicit empty Operator bootstrap setting.'
Assert-Setup ($operatorSettings['SMARTPARK_OPERATOR_EMAIL'] -ceq $originalOperator) 'Optional override rewrote the existing Operator identity.'
$env:DevelopmentOperator__Email = 'synthetic-stale-bootstrap@example.test'
& (Join-Path $operatorFixture 'scripts/run-schema-service.ps1') -Service User
Assert-Setup ($global:runnerEnvironment.ContainsKey('DevelopmentOperator__Email') -and [string]::IsNullOrWhiteSpace($global:runnerEnvironment['DevelopmentOperator__Email'])) 'User host inherited stale Operator bootstrap despite explicit empty override.'
$operatorLines = @([IO.File]::ReadAllLines($operatorEnv) | Where-Object { $_ -notmatch '^DevelopmentOperator__Email=' })
[IO.File]::WriteAllLines($operatorEnv, $operatorLines, [Text.UTF8Encoding]::new($false))
Invoke-Fixture $operatorFixture
Assert-Setup ($global:setupTestSecretMaps['User']['DevelopmentOperator:Email'] -ceq $originalOperator) 'Removing the override did not restore normal Operator bootstrap configuration.'
& (Join-Path $operatorFixture 'scripts/run-schema-service.ps1') -Service User
Assert-Setup ($global:runnerEnvironment['DevelopmentOperator__Email'] -ceq $originalOperator) 'User host did not restore configured Operator bootstrap after override removal.'
Write-Output 'PASS: explicit optional Operator bootstrap override, setup/host precedence, stale override prevention and default restoration (synthetic only).'

$global:setupTestSecretMaps = @{}
$mediaFixture = New-Fixture 'media'
Invoke-Fixture $mediaFixture
$mediaEnv = Join-Path $mediaFixture '.env'
$mediaFields = @{'CloudName'='CLOUD_NAME'; 'ApiKey'='API_KEY'; 'ApiSecret'='API_SECRET'}
Assert-Setup ($global:setupTestSecretMaps['User']['MediaStorage:Enabled'] -eq 'false') 'Media must default off.'
foreach ($service in @('User','Parking','Reservation','Payment')) {
    foreach ($field in $mediaFields.Keys) { Assert-Setup (!$global:setupTestSecretMaps[$service].ContainsKey('MediaStorage:Cloudinary:' + $field)) 'Setup generated provider credentials.' }
}
$mediaTeamFile = Join-Path $testRoot 'media-team.env'
$mediaTeamInput = & (Join-Path $mediaFixture 'scripts/load-env.ps1') -EnvPath $mediaEnv -NoExport
$mediaTeamLines = @('SMARTPARK_DEV_PASSWORD','SMARTPARK_SERVICE_KEY','SMARTPARK_ADMIN_PASSWORD') | ForEach-Object { $_ + '=' + $mediaTeamInput[$_] }
foreach ($field in $mediaFields.GetEnumerator()) { $mediaTeamLines += 'SMARTPARK_CLOUDINARY_' + $field.Value + '=synthetic-cloud-' + $field.Key }
[IO.File]::WriteAllLines($mediaTeamFile, $mediaTeamLines)
Invoke-Fixture $mediaFixture @{CredentialMode='Team'; TeamEnvPath=$mediaTeamFile}
foreach ($service in @('User','Parking','Reservation','Payment')) {
    foreach ($field in $mediaFields.Keys) { Assert-Setup ($global:setupTestSecretMaps[$service]['MediaStorage:Cloudinary:' + $field] -ceq ('synthetic-cloud-' + $field)) 'Shared media credential import failed.' }
    if ($service -ne 'User') { Assert-Setup (!$global:setupTestSecretMaps[$service].ContainsKey('MediaStorage:Enabled')) 'Media switch leaked to another service.' }
}
$mediaWrites = $global:setupTestSecretWrites
Invoke-Fixture $mediaFixture @{CredentialMode='Team'; TeamEnvPath=$mediaTeamFile}
Assert-Setup ($global:setupTestSecretWrites -eq $mediaWrites) 'Media rerun was not idempotent.'
$mediaBeforeConflict = [IO.File]::ReadAllText($mediaEnv)
[IO.File]::AppendAllText($mediaTeamFile, "`nSMARTPARK_CLOUDINARY_API_SECRET=synthetic-cloud-conflict`n")
Expect-Failure { Invoke-Fixture $mediaFixture @{CredentialMode='Team'; TeamEnvPath=$mediaTeamFile} } 'Team/local conflict for SMARTPARK_CLOUDINARY_API_SECRET'
Assert-Setup ([IO.File]::ReadAllText($mediaEnv) -ceq $mediaBeforeConflict) 'Media conflict changed local input.'
[IO.File]::AppendAllText($mediaEnv, "`nSMARTPARK_CLOUDINARY_API_SECRET=synthetic-cloud-rotated`nSMARTPARK_USER_MEDIA_ENABLED=true`n")
Invoke-Fixture $mediaFixture
foreach ($service in @('User','Parking','Reservation','Payment')) {
    Assert-Setup ($global:setupTestSecretMaps[$service]['MediaStorage:Cloudinary:ApiSecret'] -ceq 'synthetic-cloud-rotated') 'Rotation failed.'
}
foreach ($service in @('Facility','Parking','Operation','Reservation','Payment','User')) {
    & (Join-Path $mediaFixture 'scripts/run-schema-service.ps1') -Service $service
    Assert-Setup ($global:runnerEnvironment['MediaStorage__Cloudinary__ApiSecret'] -ceq 'synthetic-cloud-rotated') 'Host media mapping failed.'
    foreach ($field in @('CloudName','ApiKey')) { Assert-Setup ($global:runnerEnvironment['MediaStorage__Cloudinary__' + $field] -ceq ('synthetic-cloud-' + $field)) 'Host media field missing.' }
    if ($service -eq 'User') { Assert-Setup ($global:runnerEnvironment['MediaStorage__Enabled'] -eq 'true') 'User media opt-in missing.' }
    else { Assert-Setup (!$global:runnerEnvironment.ContainsKey('MediaStorage__Enabled') -and !$global:runnerEnvironment.ContainsKey('SMARTPARK_USER_MEDIA_ENABLED')) 'Media switch reached a non-owner host.' }
}
# Preserve absent versus explicit false/true media switches in the launching shell.
# The non-User child must receive neither switch, and the runner must restore the
# prior shell state after it exits (including on PowerShell 7 / .NET 10).
$mediaSwitchNames = @('MediaStorage__Enabled','SMARTPARK_USER_MEDIA_ENABLED')
$priorMediaSwitches = @{}
foreach ($name in $mediaSwitchNames) { $priorMediaSwitches[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }
try {
    foreach ($baseline in @('absent','false','true')) {
        foreach ($name in $mediaSwitchNames) {
            if ($baseline -eq 'absent') {
                [Environment]::SetEnvironmentVariable($name, [Management.Automation.Language.NullString]::Value, 'Process')
            } else {
                [Environment]::SetEnvironmentVariable($name, $baseline, 'Process')
            }
        }
        & (Join-Path $mediaFixture 'scripts/run-schema-service.ps1') -Service Payment
        foreach ($name in $mediaSwitchNames) {
            Assert-Setup (!$global:runnerEnvironment.ContainsKey($name)) 'Non-User child received a media switch.'
            $currentEnvironment = [Environment]::GetEnvironmentVariables('Process')
            if ($baseline -eq 'absent') {
                Assert-Setup (!$currentEnvironment.Contains($name)) 'Absent media switch became an empty shell override.'
            } else {
                Assert-Setup ($currentEnvironment.Contains($name) -and $currentEnvironment[$name] -ceq $baseline) 'Explicit media switch was not restored.'
            }
        }
    }
} finally {
    foreach ($name in $mediaSwitchNames) {
        if ($null -eq $priorMediaSwitches[$name]) {
            [Environment]::SetEnvironmentVariable($name, [Management.Automation.Language.NullString]::Value, 'Process')
        } else {
            [Environment]::SetEnvironmentVariable($name, $priorMediaSwitches[$name], 'Process')
        }
    }
}
Write-Host 'PASS: absent/false/true media switches are isolated from non-User children and restored exactly.'

# Removed and blank input must both erase stale mapped and raw credentials.
foreach ($removalMode in @('missing','blank')) {
    $mediaLines = @([IO.File]::ReadAllLines($mediaEnv) | Where-Object { $_ -notmatch '^SMARTPARK_(CLOUDINARY_|USER_MEDIA_ENABLED)' })
    if ($removalMode -eq 'blank') { foreach ($field in $mediaFields.Values) { $mediaLines += 'SMARTPARK_CLOUDINARY_' + $field + '=' } }
    [IO.File]::WriteAllLines($mediaEnv, $mediaLines)
    Invoke-Fixture $mediaFixture
    Assert-Setup ($global:setupTestSecretMaps['User']['MediaStorage:Enabled'] -eq 'false') 'Removed switch did not disable media.'
    foreach ($service in @('User','Parking','Reservation','Payment')) {
        foreach ($field in $mediaFields.Keys) { Assert-Setup (!$global:setupTestSecretMaps[$service].ContainsKey('MediaStorage:Cloudinary:' + $field)) 'Removed media secret retained.' }
    }
    foreach ($service in @('User','Facility','Parking','Operation','Reservation','Payment')) {
        $env:SMARTPARK_CLOUDINARY_API_SECRET = 'synthetic-cloud-stale'
        $env:MediaStorage__Cloudinary__ApiSecret = 'synthetic-cloud-stale'
        & (Join-Path $mediaFixture 'scripts/run-schema-service.ps1') -Service $service
        Assert-Setup ([string]::IsNullOrWhiteSpace($global:runnerEnvironment['MediaStorage__Cloudinary__ApiSecret'])) 'Removed mapped media credential inherited.'
        Assert-Setup ([string]::IsNullOrWhiteSpace($global:runnerEnvironment['SMARTPARK_CLOUDINARY_API_SECRET'])) 'Removed raw media credential inherited.'
        Assert-Setup ($env:MediaStorage__Cloudinary__ApiSecret -ceq 'synthetic-cloud-stale') 'Runner did not restore caller environment.'
    }
}
Remove-Item Env:SMARTPARK_CLOUDINARY_API_SECRET, Env:MediaStorage__Cloudinary__ApiSecret
Assert-Setup ([IO.File]::ReadAllText((Join-Path $mediaFixture 'FE/.env')) -notmatch 'CLOUDINARY|synthetic-cloud-') 'Provider configuration reached frontend.'
Write-Output 'PASS: optional media imports, rotation, removal, idempotence, host aliases, feature isolation and frontend/log secret isolation.'
Write-Output 'PASS: opt-in Assistant preflight order, default schema flow, final dispatch, env preservation and incompatible-option guards.'
Write-Output "Scratch evidence retained at $testRoot"
Write-Output ('PowerShell version: ' + $PSVersionTable.PSVersion.ToString())

$appRunner = Join-Path $jwtFixture 'scripts/run-app-service.ps1'
foreach ($file in @(
    'scripts/run-app-service.ps1',
    'scripts/reservation-key-mounts.ps1',
    'scripts/parking-history-key-mounts.ps1',
    'scripts/discovery-docker.ps1',
    'compose.app.yml',
    'compose.reservation-private-key.yml',
    'compose.reservation-public-key.yml',
    'compose.parking-history-private-key.yml',
    'compose.parking-history-public-key.yml'
)) {
    Copy-Item -LiteralPath (Join-Path $sourceRoot $file) -Destination (Join-Path $jwtFixture $file) -Force
}
$keyDirectory = Join-Path $jwtFixture '.cache'
[IO.Directory]::CreateDirectory($keyDirectory) | Out-Null
$privateFixturePath = Join-Path $keyDirectory 'fixture-user-operations-private.pem'
$publicFixturePath = Join-Path $keyDirectory 'fixture-user-operations-public.pem'
[IO.File]::WriteAllText($privateFixturePath, 'synthetic-private-key-fixture')
[IO.File]::WriteAllText($publicFixturePath, 'synthetic-public-key-fixture')
[IO.File]::AppendAllText((Join-Path $jwtFixture '.env'), "`nSMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH=.cache/fixture-user-operations-private.pem`nSMARTPARK_USER_OPERATIONS_PUBLIC_KEY_PATH=.cache/fixture-user-operations-public.pem`n")
$global:setupTestDockerCalls = @()
$global:setupTestDockerEnvironment = @{}
function docker {
    $global:setupTestDockerCalls += ,@($args)
    $global:setupTestDockerEnvironment = @{
        PrivatePath = [Environment]::GetEnvironmentVariable('SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH', 'Process')
        PublicPath = [Environment]::GetEnvironmentVariable('SMARTPARK_USER_OPERATIONS_PUBLIC_KEY_PATH', 'Process')
        PrivatePem = [Environment]::GetEnvironmentVariable('ParkingHistoryIntegration__UserServicePrivateKeyPem', 'Process')
        RawPrivatePem = [Environment]::GetEnvironmentVariable('SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PEM', 'Process')
    }
    $global:LASTEXITCODE = 0
    if ($args[0] -eq 'compose' -and $args -contains 'ps') {
        return '{"State":"running","Health":"healthy"}'
    }
}
$previousHistoryPrivatePem = $env:ParkingHistoryIntegration__UserServicePrivateKeyPem
$previousHistoryRawPrivatePem = $env:SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PEM
try {
    $env:ParkingHistoryIntegration__UserServicePrivateKeyPem = 'synthetic-inherited-history-private'
    $env:SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PEM = 'synthetic-inherited-history-private'
    & $appRunner -Service User -NoBuild -NoLogWindow
    Assert-Setup (!$global:setupTestDockerEnvironment.PrivatePem -and !$global:setupTestDockerEnvironment.RawPrivatePem) 'User Docker runner inherited inline history private-key material.'
    Assert-Setup ($env:ParkingHistoryIntegration__UserServicePrivateKeyPem -ceq 'synthetic-inherited-history-private' -and $env:SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PEM -ceq 'synthetic-inherited-history-private') 'User Docker runner did not restore caller history environment.'
$userUp = @($global:setupTestDockerCalls | Where-Object { $_ -contains 'up' })[0]
$userComposeArgs = $userUp -join '|'
Assert-Setup ($userComposeArgs.Contains('compose.parking-history-private-key.yml')) 'User Docker runner omitted the private key mount override.'
Assert-Setup (!$userComposeArgs.Contains('compose.parking-history-public-key.yml')) 'User Docker runner mounted the public key for another service.'
Assert-Setup ($global:setupTestDockerEnvironment.PrivatePath -ceq $privateFixturePath) 'User Docker runner did not resolve the host private-key path.'
Assert-Setup (!$global:setupTestDockerEnvironment.PublicPath) 'User Docker runner received the public verification path.'
$global:setupTestDockerCalls = @()
& $appRunner -Service Operation -NoBuild -NoLogWindow
$operationUp = @($global:setupTestDockerCalls | Where-Object { $_ -contains 'up' })[0]
$operationComposeArgs = $operationUp -join '|'
Assert-Setup ($operationComposeArgs.Contains('compose.parking-history-public-key.yml')) 'Operation Docker runner omitted the public key mount override.'
Assert-Setup (!$operationComposeArgs.Contains('compose.parking-history-private-key.yml')) 'Operation Docker runner mounted UserService private signing material.'
Assert-Setup (!$global:setupTestDockerEnvironment.PrivatePath) 'Operation Docker runner received the private signing path.'
Assert-Setup ($global:setupTestDockerEnvironment.PublicPath -ceq $publicFixturePath) 'Operation Docker runner did not resolve the host public-key path.'
Assert-Setup (!$global:setupTestDockerEnvironment.PrivatePem -and !$global:setupTestDockerEnvironment.RawPrivatePem) 'Operation Docker runner inherited history private-key material.'
} finally {
    if ($null -eq $previousHistoryPrivatePem) { Remove-Item Env:ParkingHistoryIntegration__UserServicePrivateKeyPem -ErrorAction SilentlyContinue }
    else { $env:ParkingHistoryIntegration__UserServicePrivateKeyPem = $previousHistoryPrivatePem }
    if ($null -eq $previousHistoryRawPrivatePem) { Remove-Item Env:SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PEM -ErrorAction SilentlyContinue }
    else { $env:SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PEM = $previousHistoryRawPrivatePem }
}
Write-Output 'PASS: Docker runner selects recipient-specific read-only parking-history key mounts and resolves host paths.'
