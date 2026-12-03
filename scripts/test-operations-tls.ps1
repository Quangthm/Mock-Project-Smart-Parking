#requires -Version 5.1
param([string]$FixtureDirectory)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'operations-tls.ps1')
$ownsFixture = !$FixtureDirectory
$cache = [IO.Path]::GetFullPath((Join-Path $root '.cache'))
if ($ownsFixture) {
    if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Generate synthetic TLS fixtures with PowerShell 7 first.' }
    $FixtureDirectory = Join-Path $cache ('operations-tls-test-' + [Guid]::NewGuid().ToString('N'))
    $null = New-Item -ItemType Directory -Path $FixtureDirectory
}
$FixtureDirectory = (Resolve-Path -LiteralPath $FixtureDirectory).Path
$password = 'synthetic-test-password'
$cases = 0
function Assert-Tls([bool]$Condition, [string]$Message) { if (!$Condition) { throw $Message } }
function New-TlsSettings([string]$Leaf = 'valid.pfx', [string]$Ca = 'ca.crt') {
    return @{
        SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH = Join-Path $FixtureDirectory $Leaf
        SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD = $password
        SMARTPARK_ASSISTANT_DOCKER_OPERATIONS_CA_PATH = Join-Path $FixtureDirectory $Ca
    }
}
function Reject-Tls([hashtable]$Settings) {
    $rejected = $false
    try { $null = Get-OperationsTlsConfiguration $Settings $FixtureDirectory }
    catch {
        if ($_.Exception.Message.Contains($password)) { throw 'TLS validation leaked a password.' }
        $rejected = $true
    }
    Assert-Tls $rejected 'Invalid TLS material was accepted.'
}
try {
    if ($ownsFixture) {
        $now = [DateTimeOffset]::UtcNow
        $caKey = [Security.Cryptography.RSA]::Create(2048)
        $request = [Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=Synthetic Operations CA', $caKey,
            [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $request.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($true,$false,0,$true))
        $request.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new(
            [Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyCertSign,$true))
        $ca = $request.CreateSelfSigned($now.AddDays(-10),$now.AddDays(10))
        try {
            [IO.File]::WriteAllText((Join-Path $FixtureDirectory 'ca.crt'),$ca.ExportCertificatePem())
            foreach ($scenario in @('valid','wrong-san','wrong-eku','expired')) {
                $key = [Security.Cryptography.RSA]::Create(2048)
                $leaf = $server = $null
                try {
                    $request = [Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=Synthetic server',$key,
                        [Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
                    $san = [Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new()
                    $san.AddDnsName($(if ($scenario -eq 'wrong-san') {'other-service'} else {'operation-service'}))
                    $request.CertificateExtensions.Add($san.Build())
                    $request.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($false,$false,0,$true))
                    $usage = [Security.Cryptography.OidCollection]::new()
                    $null = $usage.Add([Security.Cryptography.Oid]::new($(if ($scenario -eq 'wrong-eku') {'1.3.6.1.5.5.7.3.2'} else {'1.3.6.1.5.5.7.3.1'})))
                    $request.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($usage,$true))
                    $end = if ($scenario -eq 'expired') {$now.AddHours(-1)} else {$now.AddDays(1)}
                    $leaf = $request.Create($ca,$now.AddDays(-1),$end,[byte[]](1..16))
                    $server = [Security.Cryptography.X509Certificates.RSACertificateExtensions]::CopyWithPrivateKey($leaf,$key)
                    [IO.File]::WriteAllBytes((Join-Path $FixtureDirectory "$scenario.pfx"),$server.Export([Security.Cryptography.X509Certificates.X509ContentType]::Pfx,$password))
                    if ($scenario -eq 'valid') { [IO.File]::WriteAllBytes((Join-Path $FixtureDirectory 'public-only.cer'),$leaf.RawData) }
                } finally { if ($server) {$server.Dispose()}; if ($leaf) {$leaf.Dispose()}; $key.Dispose() }
            }
            $expired = $request = $null
            $request = [Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=Synthetic wrong CA',$caKey,
                [Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
            $request.CertificateExtensions.Add([Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($true,$false,0,$true))
            $wrong = $request.CreateSelfSigned($now.AddDays(-2),$now.AddDays(2))
            try { [IO.File]::WriteAllText((Join-Path $FixtureDirectory 'wrong-ca.crt'),$wrong.ExportCertificatePem()) } finally {$wrong.Dispose()}
            $expired = $request.CreateSelfSigned($now.AddDays(-2),$now.AddDays(-1))
            try { [IO.File]::WriteAllText((Join-Path $FixtureDirectory 'expired-ca.crt'),$expired.ExportCertificatePem()) } finally {$expired.Dispose()}
            $protectionKey = [Security.Cryptography.RSA]::Create(2048)
            try {
                $request = [Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=Synthetic keyring',$protectionKey,
                    [Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
                $protection = $request.CreateSelfSigned($now.AddDays(-1),$now.AddDays(1))
                try { [IO.File]::WriteAllBytes((Join-Path $FixtureDirectory 'keyring.pfx'),$protection.Export([Security.Cryptography.X509Certificates.X509ContentType]::Pfx,$password)) } finally {$protection.Dispose()}
                [IO.File]::WriteAllText((Join-Path $FixtureDirectory 'public.pem'),$protectionKey.ExportSubjectPublicKeyInfoPem())
            } finally {$protectionKey.Dispose()}
        } finally { $ca.Dispose(); $caKey.Dispose() }
    }
    $settings = New-TlsSettings
    $tls = Get-OperationsTlsConfiguration $settings $FixtureDirectory
    Assert-Tls ($tls.CertificatePath -eq $settings.SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH) 'Valid Operations PFX rejected.'
    $cases++
    foreach ($leaf in @('wrong-san.pfx','wrong-eku.pfx','expired.pfx','public-only.cer','missing.pfx')) { Reject-Tls (New-TlsSettings $leaf); $cases++ }
    foreach ($ca in @('wrong-ca.crt','expired-ca.crt','missing.crt')) { Reject-Tls (New-TlsSettings 'valid.pfx' $ca); $cases++ }
    $bad = New-TlsSettings; $bad.SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD = 'wrong-password'; Reject-Tls $bad; $cases++
    foreach ($key in @('SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH','SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD')) {
        $bad = New-TlsSettings; $bad.Remove($key); Reject-Tls $bad; $cases++
    }
    Assert-Tls ($null -eq (Get-OperationsTlsConfiguration @{} $FixtureDirectory)) 'User-only or external-trust configuration required local Operations credentials.'
    $cases++
    # Readiness is read-only: validate the supported local origin using the real checker.
    $envFile = Join-Path $FixtureDirectory 'check.env'
    $lines = @('Assistant__Reads__Operations__Enabled=true','Assistant__Reads__Operations__Origin=https://operation-service:8443',
        'Assistant__Reads__Search__Enabled=true','Assistant__Reads__Search__Origin=https://operation-service:8443')
    foreach($key in $settings.Keys) { $lines += "$key=$($settings[$key])" }
    [IO.File]::WriteAllLines($envFile,$lines)
    $rows = @(& (Join-Path $PSScriptRoot 'check-assistant-setup.ps1') -EnvPath $envFile)
    Assert-Tls (@($rows | Where-Object { $_.Check -in @('Assistant__Reads__Operations__Origin','Assistant__Reads__Search__Origin') -and $_.Status -eq 'CONFIGURED' }).Count -eq 2) 'Valid local HTTPS origins rejected by checker.'
    $cases++
    # Run the real Assistant setup preflight; mock only the Docker context query.
    $keyDirectory = Join-Path $FixtureDirectory 'keys'
    $null = New-Item -ItemType Directory -Path $keyDirectory -Force
    $knowledge = Join-Path $root 'docs/03-design/ai/smartparkdocker/knowledge/0.4.1'
    $setupLines = $lines + @('Assistant__Reads__User__Enabled=false','Assistant__Faq__Pipeline=legacy',
        "Assistant__Jwt__PublicKeyFile=$(Join-Path $FixtureDirectory 'public.pem')",'Assistant__Jwt__Issuer=fixture','Assistant__Jwt__Audience=fixture',
        "Assistant__Management__KeyDirectory=$keyDirectory", "Assistant__Management__KeyEncryptionCertificatePath=$(Join-Path $FixtureDirectory 'keyring.pfx')",
        "Assistant__Management__KeyEncryptionCertificatePassword=$password", "Assistant__Guest__KnowledgeDirectory=$knowledge")
    [IO.File]::WriteAllLines($envFile,$setupLines)
    & {
        function docker { $global:LASTEXITCODE=0; if ($args[0] -ne 'context') {throw 'Unexpected Docker operation'}; 'npipe:////./pipe/synthetic-fixture' }
        $previousContext=$env:DOCKER_CONTEXT; $previousHost=$env:DOCKER_HOST
        $priorPassword=[Environment]::GetEnvironmentVariable('SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD','Process')
        try {
            $env:DOCKER_CONTEXT='synthetic'; $env:DOCKER_HOST=''
            & (Join-Path $PSScriptRoot 'setup-assistant-docker.ps1') -EnvPath $envFile -ValidateOnly
            Assert-Tls ($env:SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD -ceq $priorPassword) 'Assistant preflight exported the Operations password.'
            # A dedicated mount that contains only the Operations PFX must also be rejected.
            $privateInMount=Join-Path $keyDirectory 'operations.pfx'
            Copy-Item -LiteralPath $settings.SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH -Destination $privateInMount
            $unsafe=@($setupLines | Where-Object {$_ -notmatch '^SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH='}) + "SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH=$privateInMount"
            [IO.File]::WriteAllLines($envFile,$unsafe)
            $rejected=$false
            try { & (Join-Path $PSScriptRoot 'setup-assistant-docker.ps1') -EnvPath $envFile -ValidateOnly }
            catch { $rejected=$_.Exception.Message -like '*Operations server private material*' }
            Assert-Tls $rejected 'Assistant was allowed to mount the Operations private PFX.'
        } finally { $env:DOCKER_CONTEXT=$previousContext; $env:DOCKER_HOST=$previousHost }
    }
    $cases+=2
    # Exercise the real normal runner against a synthetic Docker command, never the daemon.
    $runnerRoot=Join-Path $FixtureDirectory 'runner'
    $runnerScripts=Join-Path $runnerRoot 'scripts'
    $null=New-Item -ItemType Directory -Path $runnerScripts -Force
    foreach($file in @('run-app-service.ps1','load-env.ps1','jwt-environment.ps1','assistant-defaults.ps1','reservation-key-mounts.ps1','operations-tls.ps1')) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination (Join-Path $runnerScripts $file)
    }
    foreach($file in @('compose.app.yml','compose.operation-tls.yml')) {Copy-Item -LiteralPath (Join-Path $root $file) -Destination $runnerRoot}
    $runnerEnv=@('SMARTPARK_ASSISTANT_DOCKER_ENABLED=false') + @($settings.Keys | ForEach-Object {"$_=$($settings[$_])"})
    [IO.File]::WriteAllLines((Join-Path $runnerRoot '.env'),$runnerEnv)
    & {
        $checks=@{Count=0}
        function docker {
            $global:LASTEXITCODE=0
            if($args[0] -eq 'compose') {
                Assert-Tls ($args -contains (Join-Path $runnerRoot 'compose.operation-tls.yml')) 'Runner omitted Operations TLS override.'
                Assert-Tls ($env:SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD -ceq $password) 'Runner did not supply Operations password only to Docker.'
                Assert-Tls ($env:SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH -ceq $settings.SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH) 'Runner lost validated PFX path.'
                $checks.Count++
                if($args -contains 'ps'){return '{"State":"running","Health":"healthy"}'}
            } elseif($args[0] -ne 'network'){throw 'Unexpected runner operation'}
        }
        $priorPassword=$env:SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD
        $null=& (Join-Path $runnerScripts 'run-app-service.ps1') -Service Operation -NoBuild -NoLogWindow 6>$null
        Assert-Tls ($checks.Count -ge 3 -and [object]::Equals([Environment]::GetEnvironmentVariable('SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD','Process'),$priorPassword)) "Runner TLS environment restoration failed (Docker checks: $($checks.Count))."
    }
    $cases++
    if ($ownsFixture) {
        # Pure Compose rendering; no daemon, image build, container or network calls.
        $composeEnv=Join-Path $FixtureDirectory 'compose.env'
        $composeValues=@{
            SMARTPARK_SERVICE_KEY='synthetic-service'; SMARTPARK_DEV_PASSWORD='synthetic-db';
            SMARTPARK_ADMIN_PASSWORD='synthetic-admin'; SMARTPARK_OWNER_PASSWORD='synthetic-owner'; SMARTPARK_OPERATOR_PASSWORD='synthetic-operator';
            SMARTPARK_OPERATOR_EMAIL='fixture-bootstrap@example.test';
            SMARTPARK_RABBITMQ_PASSWORD='synthetic-rabbit'; SMARTPARK_ASSISTANT_DOCKER_CONNECTION='synthetic-connection';
            SMARTPARK_ASSISTANT_DOCKER_ISSUER='fixture'; SMARTPARK_ASSISTANT_DOCKER_AUDIENCE='fixture'; SMARTPARK_ASSISTANT_DOCKER_PUBLIC_KEY='synthetic-public';
            SMARTPARK_ASSISTANT_DOCKER_KEYS=$keyDirectory; SMARTPARK_ASSISTANT_DOCKER_CERT=(Join-Path $FixtureDirectory 'keyring.pfx');
            SMARTPARK_ASSISTANT_DOCKER_CERT_PASSWORD='synthetic-keyring-config'; SMARTPARK_ASSISTANT_DOCKER_KNOWLEDGE=$knowledge;
            SMARTPARK_ASSISTANT_DOCKER_ORIGIN='http://localhost:5173'; SMARTPARK_USER_DOCKER_TLS_CERTIFICATE_PATH='synthetic-user.pfx';
            SMARTPARK_USER_DOCKER_TLS_CERTIFICATE_PASSWORD='synthetic-user-config'; SMARTPARK_ASSISTANT_DOCKER_USER_CA_PATH=(Join-Path $FixtureDirectory 'ca.crt')
        }
        foreach($key in $settings.Keys) {$composeValues[$key]=$settings[$key]}
        [IO.File]::WriteAllLines($composeEnv,@($composeValues.Keys | ForEach-Object {"$_=$($composeValues[$_])"}))
        $composeArgs=@('compose','--project-directory',$root,'--env-file',$composeEnv)
        foreach($file in @('compose.app.yml','compose.operation-tls.yml','compose.user-tls.yml','compose.assistant.yml','compose.assistant-trust.yml','compose.assistant-operations-trust.yml')) {
            $composeArgs+=@('-f',(Join-Path $root $file))
        }
        $dockerExe=(Get-Command docker -CommandType Application | Select-Object -First 1).Source
        $json=& $dockerExe @composeArgs config --format json 2> (Join-Path $FixtureDirectory 'compose-errors.log')
        if($LASTEXITCODE -ne 0){throw 'Synthetic Compose config rendering failed.'}
        $model=($json -join "`n") | ConvertFrom-Json
        Assert-Tls ($model.services.'operation-service'.environment.ASPNETCORE_URLS -ceq 'http://+:8080;https://+:8443') 'Operations listener regression.'
        Assert-Tls (@($model.services.'operation-service'.ports | Where-Object {$_.target -eq 8443}).Count -eq 0) 'Operations HTTPS was exposed on host.'
        Assert-Tls (@($model.services.'operation-service'.ports | Where-Object {$_.target -eq 8080 -and $_.published -eq '5055'}).Count -eq 1) 'Operations HTTP host port changed.'
        Assert-Tls (@($model.services.'operation-service'.volumes | Where-Object {$_.target -eq '/root/.aspnet/DataProtection-Keys'}).Count -eq 1) 'Operations cursor volume lost.'
        $assistant=$model.services.assistant
        foreach($target in @('/usr/local/share/ca-certificates/smartpark-user.crt','/usr/local/share/ca-certificates/smartpark-operations.crt')) {
            Assert-Tls (@($assistant.volumes | Where-Object {$_.target -eq $target -and $_.read_only}).Count -eq 1) 'Assistant CA mount missing.'
        }
        $assistantJson=$assistant | ConvertTo-Json -Depth 12
        Assert-Tls (!$assistantJson.Contains($password) -and $assistantJson -notmatch 'SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_|/run/operations-tls/server.pfx') 'Operations private material leaked into Assistant config.'
        Assert-Tls ($model.services.'user-service'.environment.ASPNETCORE_URLS -ceq 'http://+:8080;https://+:8443') 'User TLS was changed.'
        $cases++
        Assert-Tls ($model.services.'user-service'.environment.DevelopmentOperator__Email -ceq 'fixture-bootstrap@example.test') 'Absent Operator bootstrap override changed the configured identity.'
        $cases++
        [IO.File]::AppendAllText($composeEnv, "`nDevelopmentOperator__Email=`n")
        $overrideJson=& $dockerExe @composeArgs config --format json 2> (Join-Path $FixtureDirectory 'compose-errors.log')
        if($LASTEXITCODE -ne 0){throw 'Synthetic Compose explicit bootstrap override rendering failed.'}
        $overrideModel=($overrideJson -join "`n") | ConvertFrom-Json
        Assert-Tls ($overrideModel.services.'user-service'.environment.DevelopmentOperator__Email -ceq '') 'Compose did not preserve an explicit empty Operator bootstrap setting.'
        Assert-Tls ($overrideModel.services.'user-service'.environment.DevelopmentOperator__Password -ceq 'synthetic-operator') 'Optional bootstrap override changed the configured credential.'
        Assert-Tls ($overrideModel.services.'user-service'.environment.ASPNETCORE_URLS -ceq 'http://+:8080;https://+:8443') 'Optional bootstrap override changed User TLS.'
        $cases++
    }
    Write-Output "PASS: $cases Operations TLS material/readiness cases on PowerShell $($PSVersionTable.PSVersion). No live services or credentials used."
    if ($ownsFixture -and (Get-Command powershell.exe -ErrorAction SilentlyContinue)) {
        & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -FixtureDirectory $FixtureDirectory
        if ($LASTEXITCODE -ne 0) { throw 'PowerShell 5.1 TLS regression failed.' }
    }
} finally {
    if ($ownsFixture) {
        $item = Get-Item -LiteralPath $FixtureDirectory
        if ($item.Parent.FullName -ne $cache -or $item.Name -notmatch '^operations-tls-test-[a-f0-9]{32}$' -or
            ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Unexpected TLS fixture cleanup target.' }
        Remove-Item -LiteralPath $item.FullName -Recurse -Force
    }
}
