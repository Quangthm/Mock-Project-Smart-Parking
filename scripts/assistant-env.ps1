# Local Assistant settings only. The committed template is the source of defaults.
function Get-AssistantFaqEnvironment([System.Collections.IDictionary]$Settings, [string]$TemplatePath) {
    $values = @{}
    foreach ($line in [IO.File]::ReadAllLines($TemplatePath)) {
        if ($line -match '^(Assistant__Faq__[^=\s]+)=(.*)$') {
            $name = $Matches[1]
            $fallback = $Matches[2]
            $values[$name] = if ([string]::IsNullOrWhiteSpace([string]$Settings[$name])) { $fallback } else { [string]$Settings[$name] }
        }
    }
    return $values
}

function Sync-AssistantEnvironment([string]$EnvPath, [string]$TemplatePath) {
    if (!(Test-Path -LiteralPath $EnvPath -PathType Leaf)) { throw 'Assistant environment file is missing.' }
    $content = [IO.File]::ReadAllText($EnvPath)
    $present = @{}
    foreach ($line in ($content -split '\r?\n')) {
        if ($line -match '^\s*([^#=\s]+)\s*=') { $present[$Matches[1]] = $true }
    }
    $missing = @(foreach ($line in [IO.File]::ReadAllLines($TemplatePath)) {
        if ($line -match '^((?:Assistant__(?!Demo__)[^=\s]+|SMARTPARK_ASSISTANT_[^=\s]+|SMARTPARK_USER_DOCKER_TLS_[^=\s]+))=') {
            $name = $Matches[1]
            if (!$present.ContainsKey($name)) { $line; $present[$name] = $true }
        }
    })
    if (!$missing.Count) { return }
    $newline = if ($content.Contains("`r`n")) { "`r`n" } else { "`n" }
    $separator = if ($content.Length -and !$content.EndsWith("`n")) { $newline } else { '' }
    $updated = $content + $separator + $newline + '# Assistant settings added from .env.example; existing values preserved.' + $newline +
        ($missing -join $newline) + $newline
    $temporary = $EnvPath + '.assistant-' + [Guid]::NewGuid().ToString('N') + '.tmp'
    try {
        [IO.File]::WriteAllText($temporary, $updated, [Text.UTF8Encoding]::new($false))
        [IO.File]::Replace($temporary, $EnvPath, [System.Management.Automation.Language.NullString]::Value)
    } finally {
        if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -ErrorAction Stop }
    }
    Write-Host "Added $($missing.Count) missing Assistant settings to .env; existing values preserved."
}
