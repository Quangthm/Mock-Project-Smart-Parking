#requires -Version 5.1
<#
.SYNOPSIS
    Seed or preview the isolated MVP demo from Windows PowerShell 5.1 or PowerShell 7.
.DESCRIPTION
    The ledger uses the project's net10.0 pricing and reservation assemblies.
    Install PowerShell 7 running on .NET 10 or newer (for example, PowerShell 7.6).
    Older hosts automatically launch that runtime without changing the fixture.
    -Preview is offline. Database writes still require an authorized isolated project.
    Parameters, including an optional SecureString password, travel through an inherited
    anonymous pipe, never through command arguments, environment variables or files.
#>
[CmdletBinding()]
param(
    [string]$ReferenceTime,
    [switch]$Reset,
    [switch]$Preview,
    [ValidatePattern('^[a-z0-9][a-z0-9_-]*$')][string]$IsolatedProject,
    [securestring]$FixturePassword
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$worker = Join-Path $PSScriptRoot 'seed-mvp-data.core.ps1'
if (!(Test-Path -LiteralPath $worker -PathType Leaf)) {
    throw 'MVP seed worker is missing. Restore scripts/seed-mvp-data.core.ps1 from this checkout.'
}

if ($PSVersionTable.PSVersion -ge [version]'7.3' -and [Environment]::Version.Major -ge 10) {
    & $worker @PSBoundParameters
    return
}

# Probe the actual runtime: installing the .NET SDK does not upgrade pwsh's runtime.
$candidates = @(
    Get-Command pwsh.exe,pwsh -CommandType Application -All -ErrorAction SilentlyContinue |
        Select-Object -ExpandProperty Source
    if ($env:ProgramFiles) { Join-Path $env:ProgramFiles 'PowerShell/7/pwsh.exe' }
) | Select-Object -Unique
$runtime = $null
foreach ($candidate in $candidates) {
    if (!(Test-Path -LiteralPath $candidate -PathType Leaf)) { continue }
    try {
        $null = & $candidate -NoLogo -NoProfile -NonInteractive -Command 'if ($PSVersionTable.PSVersion -ge [version]"7.3" -and [Environment]::Version.Major -ge 10) { exit 0 }; exit 1' 2>$null
        if ($LASTEXITCODE -eq 0) { $runtime = $candidate; break }
    } catch { continue }
}
if (!$runtime) {
    throw 'MVP seed requires PowerShell 7 running on .NET 10 or newer (for example, PowerShell 7.6). Install it and expose pwsh on PATH, then retry this same command. No data was written.'
}

$parameters = @{}
foreach ($entry in $PSBoundParameters.GetEnumerator()) {
    $parameters[$entry.Key] = if ($entry.Value -is [System.Management.Automation.SwitchParameter]) {
        $entry.Value.IsPresent
    } else { $entry.Value }
}
$pipe = [IO.Pipes.AnonymousPipeServerStream]::new(
    [IO.Pipes.PipeDirection]::Out, [IO.HandleInheritability]::Inheritable)
$process = $null
$writer = $null
$payload = $null
try {
    $handle = $pipe.GetClientHandleAsString()
    # Only the inherited handle is in the command. Console stdin remains available
    # for Read-Host, so both the project and masked password prompts still work.
    $bootstrap = @'
$ErrorActionPreference = 'Stop'
try {
    if ($PSVersionTable.PSVersion -lt [version]'7.3' -or [Environment]::Version.Major -lt 10) {
        throw 'MVP seed worker requires PowerShell 7 on .NET 10 or newer.'
    }
    $pipe = [IO.Pipes.AnonymousPipeClientStream]::new([IO.Pipes.PipeDirection]::In, '__PIPE_HANDLE__')
    $reader = [IO.StreamReader]::new($pipe, [Text.Encoding]::UTF8)
    try { $packet = [System.Management.Automation.PSSerializer]::Deserialize($reader.ReadToEnd()) }
    finally { $reader.Dispose(); $pipe.Dispose() }
    $parameters = $packet.Parameters
    & $packet.Script @parameters
    exit 0
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
'@
    $bootstrap = $bootstrap.Replace('__PIPE_HANDLE__', $handle)
    $startInfo = [Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $runtime
    $startInfo.UseShellExecute = $false
    $startInfo.Arguments = '-NoLogo -NoProfile -OutputFormat Text -EncodedCommand ' +
        [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($bootstrap))
    $process = [Diagnostics.Process]::Start($startInfo)
    $pipe.DisposeLocalCopyOfClientHandle()
    $payload = [System.Management.Automation.PSSerializer]::Serialize(@{Script=$worker; Parameters=$parameters})
    $writer = [IO.StreamWriter]::new($pipe, [Text.UTF8Encoding]::new($false))
    $writer.Write($payload)
    $writer.Dispose()
    $writer = $null
    $payload = $null
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw "MVP seed worker failed (exit code $($process.ExitCode)). See the preceding error. No automatic retry was attempted." }
} finally {
    $payload = $null
    if ($writer) { $writer.Dispose() }
    $pipe.Dispose()
    if ($process) { $process.Dispose() }
}
