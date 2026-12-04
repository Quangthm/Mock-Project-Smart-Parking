function Get-ParkingHistoryKeyMounts([hashtable]$Settings, [string]$Root, [string]$Service) {
    $files = @()
    $environment = @{}
    $entries = @()
    if ($Service -in @('User', 'All')) {
        $entries += @{ Name = 'SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH'; Kind = 'private' }
    }
    if ($Service -in @('Operation', 'All')) {
        $entries += @{ Name = 'SMARTPARK_USER_OPERATIONS_PUBLIC_KEY_PATH'; Kind = 'public' }
    }

    foreach ($entry in $entries) {
        $configuredPath = [string]$Settings[$entry.Name]
        if ([string]::IsNullOrWhiteSpace($configuredPath)) { continue }
        $path = Resolve-LocalKeyFilePath $configuredPath $Root $entry.Name
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) {
            Write-Warning "$($entry.Name) does not identify an existing file; parking history will fail closed while this service's other endpoints remain available."
            continue
        }
        $environment[$entry.Name] = (Resolve-Path -LiteralPath $path).Path
        $files += Join-Path $Root "compose.parking-history-$($entry.Kind)-key.yml"
    }
    return @{ Files = $files; Environment = $environment }
}
