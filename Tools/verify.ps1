<#
.SYNOPSIS
    Verifies the "Where are u" Unity 6000.7.0f1 project in batch mode.
.DESCRIPTION
    Phase 0 version: runs batch-mode import and script compilation checks.
    Exits with 0 on success and 1 on failure.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
$Proj = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$LogsDir = Join-Path $Proj 'Logs'

function Write-StepResult {
    param(
        [Parameter(Mandatory)] [string]$Status,
        [Parameter(Mandatory)] [string]$Step,
        [Parameter(Mandatory)] [string]$Detail
    )
    Write-Host "[$Status] $Step - $Detail"
}

# Rule 2: refuse to run while the Unity Editor is open.
$runningUnity = Get-Process -Name 'Unity' -ErrorAction SilentlyContinue
if ($null -ne $runningUnity) {
    Write-StepResult -Status 'FAIL' -Step 'Precheck' -Detail 'Unity Editor is currently running. Close it before running verify.ps1.'
    exit 1
}

if (-not (Test-Path -LiteralPath $Unity)) {
    Write-StepResult -Status 'FAIL' -Step 'Precheck' -Detail "Unity 6000.7.0f1 not found at $Unity"
    exit 1
}

if (-not (Test-Path -LiteralPath $LogsDir)) {
    New-Item -ItemType Directory -Path $LogsDir -Force | Out-Null
}

# Step 1: Import and compile
$compileLog = Join-Path $LogsDir 'verify-compile.log'
if (Test-Path -LiteralPath $compileLog) {
    Remove-Item -LiteralPath $compileLog -Force
}

$compileArgs = @(
    '-batchmode',
    '-nographics',
    '-quit',
    '-projectPath', "`"$Proj`"",
    '-logFile', "`"$compileLog`""
)

$proc = Start-Process -FilePath $Unity -ArgumentList $compileArgs -Wait -PassThru -NoNewWindow
$exitCode = $proc.ExitCode

$logExists = Test-Path -LiteralPath $compileLog
$licenseMatches = @()
$errorMatches = @()

if ($logExists) {
    $licenseMatches = @(Select-String -LiteralPath $compileLog -Pattern 'No valid Unity Editor license|Entitlement.*failed|License activation failed')
    $errorMatches = @(Select-String -LiteralPath $compileLog -Pattern 'error CS\d+|Scripts have compiler errors')
}

if ($licenseMatches.Count -gt 0) {
    Write-StepResult -Status 'FAIL' -Step 'Compile' -Detail 'Unity batch mode failed on licensing. Open the project once in the Unity Editor and retry.'
    exit 1
}

if ($exitCode -ne 0 -or -not $logExists -or $errorMatches.Count -gt 0) {
    $reason = "exit=$exitCode, compilerErrors=$($errorMatches.Count), log=$compileLog"
    Write-StepResult -Status 'FAIL' -Step 'Compile' -Detail $reason
    foreach ($match in ($errorMatches | Select-Object -First 20)) {
        Write-Host "  L$($match.LineNumber): $($match.Line.Trim())"
    }
    exit 1
}

Write-StepResult -Status 'PASS' -Step 'Compile' -Detail "exit=0, log=$compileLog"
exit 0
