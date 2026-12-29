<#
.SYNOPSIS
    Builds the Windows x64 standalone player for "Where are u" into Builds\Windows\.
.DESCRIPTION
    Invokes Unity 6000.7.0f1 in batch mode to execute WhereAreU.Editor.Build.BuildPlayer.BuildWindowsBatch.
    Refuses to run while the Unity Editor is open. Exits with 0 on success and 1 on failure.
#>
[CmdletBinding()]
param(
    [string]$OutputDir,
    [switch]$Development
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
$Proj = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$LogsDir = Join-Path $Proj 'Logs'
$BuildLog = Join-Path $LogsDir 'build-windows.log'

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $Proj 'Builds\Windows'
} elseif (-not [System.IO.Path]::IsPathRooted($OutputDir)) {
    $OutputDir = Join-Path $Proj $OutputDir
}

$ExePath = if ($OutputDir.EndsWith('.exe', [System.StringComparison]::OrdinalIgnoreCase)) {
    $OutputDir
} else {
    Join-Path $OutputDir 'WhereAreU.exe'
}
$ResolvedOutputDir = Split-Path -Path $ExePath -Parent

function Write-BuildResult {
    param(
        [Parameter(Mandatory)] [string]$Status,
        [Parameter(Mandatory)] [string]$Detail
    )
    Write-Host "[$Status] BuildWindows - $Detail"
}

function Test-LicenseFailure {
    param([Parameter(Mandatory)] [string]$LogPath)
    if (-not (Test-Path -LiteralPath $LogPath)) {
        return $false
    }

    $matches = @(Select-String -LiteralPath $LogPath -Pattern 'No valid Unity Editor license|Entitlement.*failed|License activation failed')
    return $matches.Count -gt 0
}

# Rule 2: refuse to run while the Unity Editor is open.
$runningUnity = Get-Process -Name 'Unity' -ErrorAction SilentlyContinue
if ($null -ne $runningUnity) {
    Write-BuildResult -Status 'FAIL' -Detail 'Unity Editor is currently running. Close it before running build.ps1.'
    exit 1
}

if (-not (Test-Path -LiteralPath $Unity)) {
    Write-BuildResult -Status 'FAIL' -Detail "Unity 6000.7.0f1 not found at $Unity"
    exit 1
}

if (-not (Test-Path -LiteralPath $LogsDir)) {
    New-Item -ItemType Directory -Path $LogsDir -Force | Out-Null
}

if (Test-Path -LiteralPath $BuildLog) {
    Remove-Item -LiteralPath $BuildLog -Force
}

$argsList = @(
    '-batchmode',
    '-nographics',
    '-quit',
    '-projectPath', "`"$Proj`"",
    '-buildTarget', 'Win64',
    '-executeMethod', 'WhereAreU.Editor.Build.BuildPlayer.BuildWindowsBatch',
    '-buildOutput', "`"$ExePath`"",
    '-logFile', "`"$BuildLog`""
)

if ($Development) {
    $argsList += '-development'
}

$proc = Start-Process -FilePath $Unity -ArgumentList $argsList -Wait -PassThru -NoNewWindow
$exitCode = $proc.ExitCode

if (Test-LicenseFailure -LogPath $BuildLog) {
    Write-BuildResult -Status 'FAIL' -Detail 'Unity batch mode failed on licensing. Open the project once in the Unity Editor and retry.'
    exit 1
}

$dataDir = Join-Path $ResolvedOutputDir 'WhereAreU_Data'
$exeExists = Test-Path -LiteralPath $ExePath
$dataExists = Test-Path -LiteralPath $dataDir

if ($exitCode -ne 0 -or -not $exeExists -or -not $dataExists) {
    Write-BuildResult -Status 'FAIL' -Detail "exit=$exitCode, exeExists=$exeExists, dataExists=$dataExists, log=$BuildLog"
    if (Test-Path -LiteralPath $BuildLog) {
        $errLines = @(Select-String -LiteralPath $BuildLog -Pattern 'error CS\d+|\[BuildPlayer\] Failed|BuildFailedException|Error building Player')
        foreach ($line in ($errLines | Select-Object -First 20)) {
            Write-Host "  L$($line.LineNumber): $($line.Line.Trim())"
        }
    }
    exit 1
}

$totalBytes = (Get-ChildItem -LiteralPath $ResolvedOutputDir -Recurse -File | Measure-Object -Property Length -Sum).Sum
$sizeMb = [Math]::Round($totalBytes / 1MB, 1)
Write-BuildResult -Status 'PASS' -Detail "output=$ExePath, size=${sizeMb}MB, log=$BuildLog"
exit 0
