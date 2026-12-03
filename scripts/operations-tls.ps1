# Host-side validation only. Adapted from the retained User TLS validation and
# the certificate-only part of the retired Discovery helper; no env/credential writes.
function Get-OperationsPublicCaPath {
    param([System.Collections.IDictionary]$Settings, [string]$EnvDirectory, [switch]$Required)
    $name = 'SMARTPARK_ASSISTANT_DOCKER_OPERATIONS_CA_PATH'
    $path = [string]$Settings[$name]
    if (!$path) {
        if ($Required) { throw "Configure $name with the public CA for Operations HTTPS." }
        return $null
    }
    if (![IO.Path]::IsPathRooted($path)) { $path = Join-Path $EnvDirectory $path }
    $certificate = $null
    try {
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw 'Missing CA.' }
        $pem = [IO.File]::ReadAllText($path)
        if ($pem -notmatch '(?s)\A\s*-----BEGIN CERTIFICATE-----\s+[A-Za-z0-9+/=\r\n]+-----END CERTIFICATE-----\s*\z') {
            throw 'Expected public certificate only.'
        }
        $certificate = [Security.Cryptography.X509Certificates.X509Certificate2]::new($path)
        $constraints = @($certificate.Extensions | Where-Object { $_.Oid.Value -eq '2.5.29.19' })
        if ($certificate.HasPrivateKey -or $certificate.NotBefore.ToUniversalTime() -gt [DateTime]::UtcNow -or
            $certificate.NotAfter.ToUniversalTime() -le [DateTime]::UtcNow -or $constraints.Count -ne 1 -or
            !$constraints[0].CertificateAuthority) { throw 'Invalid CA.' }
        return (Resolve-Path -LiteralPath $path).Path
    } catch { throw "Operations HTTPS requires $name to identify one valid, unexpired public CA certificate." }
    finally { if ($certificate) { $certificate.Dispose() } }
}

function Get-OperationsTlsConfiguration {
    param([System.Collections.IDictionary]$Settings, [string]$EnvDirectory)
    $pathName = 'SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH'
    $passwordName = 'SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD'
    $path = [string]$Settings[$pathName]
    $password = [string]$Settings[$passwordName]
    if (!$path -and !$password) { return $null }
    if (!$path -or !$password) { throw "Operations HTTPS requires both $pathName and $passwordName." }
    if (![IO.Path]::IsPathRooted($path)) { $path = Join-Path $EnvDirectory $path }
    $caPath = Get-OperationsPublicCaPath $Settings $EnvDirectory -Required
    $certificate = $ca = $chain = $null
    try {
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw 'Missing certificate.' }
        $certificate = [Security.Cryptography.X509Certificates.X509Certificate2]::new(
            $path, $password, [Security.Cryptography.X509Certificates.X509KeyStorageFlags]::EphemeralKeySet)
        $ca = [Security.Cryptography.X509Certificates.X509Certificate2]::new($caPath)
        $san = @($certificate.Extensions | Where-Object { $_.Oid.Value -eq '2.5.29.17' } |
            ForEach-Object { $_.Format($true) }) -join ';'
        $eku = @($certificate.Extensions | Where-Object { $_.Oid.Value -eq '2.5.29.37' } |
            ForEach-Object { $_.EnhancedKeyUsages } | Where-Object { $_.Value -eq '1.3.6.1.5.5.7.3.1' })
        if (!$certificate.HasPrivateKey -or $certificate.NotBefore.ToUniversalTime() -gt [DateTime]::UtcNow -or
            $certificate.NotAfter.ToUniversalTime() -le [DateTime]::UtcNow -or !$eku.Count -or
            $san -notmatch '(?im)(?:^|[,;\r\n])\s*(?:DNS Name=|DNS:)\s*operation-service\s*(?=$|[,;\r\n])') {
            throw 'Invalid Operations server certificate.'
        }
        $chain = [Security.Cryptography.X509Certificates.X509Chain]::new()
        $chain.ChainPolicy.RevocationMode = [Security.Cryptography.X509Certificates.X509RevocationMode]::NoCheck
        $null = $chain.ChainPolicy.ExtraStore.Add($ca)
        $null = $chain.ChainPolicy.ApplicationPolicy.Add([Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.1'))
        # PS5.1 cannot use CustomRootTrust. Permit only an uninstalled root during
        # this offline validation, pin that exact root, and reject every other error.
        # Runtime HttpClient still uses the ordinary container trust store and TLS validation.
        $chain.ChainPolicy.VerificationFlags = [Security.Cryptography.X509Certificates.X509VerificationFlags]::AllowUnknownCertificateAuthority
        $valid = $chain.Build($certificate)
        $otherErrors = @($chain.ChainStatus | Where-Object {
            $_.Status -ne [Security.Cryptography.X509Certificates.X509ChainStatusFlags]::NoError -and
            $_.Status -ne [Security.Cryptography.X509Certificates.X509ChainStatusFlags]::UntrustedRoot
        })
        if (!$valid -or $otherErrors.Count -or !$chain.ChainElements.Count -or
            $chain.ChainElements[$chain.ChainElements.Count - 1].Certificate.Thumbprint -ne $ca.Thumbprint) {
            throw 'Operations certificate does not chain to configured CA.'
        }
        return [pscustomobject]@{ CertificatePath = (Resolve-Path -LiteralPath $path).Path; PublicCaPath = $caPath }
    } catch {
        throw 'Operations HTTPS requires an unexpired server PFX with its private key, matching password, DNS SAN operation-service, server-auth usage and a chain to the configured public CA.'
    } finally {
        if ($chain) { $chain.Dispose() }
        if ($ca) { $ca.Dispose() }
        if ($certificate) { $certificate.Dispose() }
    }
}
