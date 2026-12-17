<#
.SYNOPSIS
    Verifies the "Where are u" Unity 6000.7.0f1 project in batch mode.
.DESCRIPTION
    Runs ProjectSetup + compile verification, EditMode tests, and PlayMode tests.
    Exits with 0 on success and 1 on failure.
#>
[CmdletBinding()]
param(
    [switch]$SkipTests,
    [switch]$SkipPlayMode,
    [switch]$Preview
)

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

function Test-LicenseFailure {
    param([Parameter(Mandatory)] [string]$LogPath)
    if (-not (Test-Path -LiteralPath $LogPath)) {
        return $false
    }

    $matches = @(Select-String -LiteralPath $LogPath -Pattern 'No valid Unity Editor license|Entitlement.*failed|License activation failed')
    return $matches.Count -gt 0
}

function Invoke-UnityTestSuite {
    param(
        [Parameter(Mandatory)] [ValidateSet('EditMode', 'PlayMode')] [string]$Platform
    )

    $lower = $Platform.ToLowerInvariant()
    $resultsXml = Join-Path $LogsDir "results-$lower.xml"
    $logFile = Join-Path $LogsDir "verify-$lower.log"

    if (Test-Path -LiteralPath $resultsXml) {
        Remove-Item -LiteralPath $resultsXml -Force
    }
    if (Test-Path -LiteralPath $logFile) {
        Remove-Item -LiteralPath $logFile -Force
    }

    # Do not pass -quit with -runTests; Unity exits automatically when the test run finishes.
    $argsList = @(
        '-batchmode',
        '-nographics',
        '-projectPath', "`"$Proj`"",
        '-runTests',
        '-testPlatform', $Platform,
        '-testResults', "`"$resultsXml`"",
        '-logFile', "`"$logFile`""
    )

    $proc = Start-Process -FilePath $Unity -ArgumentList $argsList -Wait -PassThru -NoNewWindow
    $exitCode = $proc.ExitCode

    if (Test-LicenseFailure -LogPath $logFile) {
        Write-StepResult -Status 'FAIL' -Step $Platform -Detail 'Unity batch mode failed on licensing. Open the project once in the Unity Editor and retry.'
        return $false
    }

    if (-not (Test-Path -LiteralPath $resultsXml)) {
        Write-StepResult -Status 'FAIL' -Step $Platform -Detail "exit=$exitCode, missing results XML ($resultsXml), log=$logFile"
        return $false
    }

    [xml]$doc = Get-Content -LiteralPath $resultsXml -Raw
    $run = $doc.'test-run'
    $total = [int]$run.total
    $passed = [int]$run.passed
    $failed = [int]$run.failed
    $skipped = [int]$run.skipped

    if ($exitCode -ne 0 -or $failed -gt 0 -or $total -eq 0) {
        Write-StepResult -Status 'FAIL' -Step $Platform -Detail "passed=$passed/$total, failed=$failed, skipped=$skipped, exit=$exitCode, log=$logFile"
        $failedCases = $doc.SelectNodes('//test-case[@result="Failed"]')
        foreach ($tc in $failedCases) {
            $msgNode = $tc.SelectSingleNode('failure/message')
            $msg = if ($null -ne $msgNode) { $msgNode.InnerText.Trim() } else { '(no failure message)' }
            Write-Host "  FAILED: $($tc.fullname) -> $msg"
        }
        return $false
    }

    Write-StepResult -Status 'PASS' -Step $Platform -Detail "passed=$passed/$total, skipped=$skipped"
    return $true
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

# Step 1: Import, compile, and run ProjectSetup.RunBatch
$compileLog = Join-Path $LogsDir 'verify-compile.log'
if (Test-Path -LiteralPath $compileLog) {
    Remove-Item -LiteralPath $compileLog -Force
}

$compileArgs = @(
    '-batchmode',
    '-nographics',
    '-quit',
    '-projectPath', "`"$Proj`"",
    '-executeMethod', 'WhereAreU.Editor.ProjectSetup.RunBatch',
    '-logFile', "`"$compileLog`""
)

$proc = Start-Process -FilePath $Unity -ArgumentList $compileArgs -Wait -PassThru -NoNewWindow
$exitCode = $proc.ExitCode

$logExists = Test-Path -LiteralPath $compileLog
$errorMatches = @()
$projectWarnings = @()

if ($logExists) {
    if (Test-LicenseFailure -LogPath $compileLog) {
        Write-StepResult -Status 'FAIL' -Step 'Compile' -Detail 'Unity batch mode failed on licensing. Open the project once in the Unity Editor and retry.'
        exit 1
    }

    $errorMatches = @(Select-String -LiteralPath $compileLog -Pattern 'error CS\d+|Scripts have compiler errors')
    $projectWarnings = @(Select-String -LiteralPath $compileLog -Pattern 'Assets[\\/]_Project.*warning CS\d+')
}

if ($exitCode -ne 0 -or -not $logExists -or $errorMatches.Count -gt 0) {
    $reason = "exit=$exitCode, compilerErrors=$($errorMatches.Count), log=$compileLog"
    Write-StepResult -Status 'FAIL' -Step 'Compile' -Detail $reason
    foreach ($match in ($errorMatches | Select-Object -First 20)) {
        Write-Host "  L$($match.LineNumber): $($match.Line.Trim())"
    }
    exit 1
}

$warnSummary = if ($projectWarnings.Count -gt 0) { ", projectWarnings=$($projectWarnings.Count)" } else { '' }
Write-StepResult -Status 'PASS' -Step 'Compile' -Detail "exit=0$warnSummary, log=$compileLog"
foreach ($w in ($projectWarnings | Select-Object -First 20)) {
    Write-Host "  WARN L$($w.LineNumber): $($w.Line.Trim())"
}

if ($SkipTests -and -not $Preview) {
    exit 0
}

if (-not $SkipTests) {
    # Step 2: EditMode tests
    if (-not (Invoke-UnityTestSuite -Platform 'EditMode')) {
        exit 1
    }

    # Step 3: PlayMode tests
    if (-not $SkipPlayMode) {
        if (-not (Invoke-UnityTestSuite -Platform 'PlayMode')) {
            exit 1
        }
    }
}

# Step 4: Optional backdrop preview capture (runs without -nographics)
if ($Preview) {
    $previewLog = Join-Path $LogsDir 'verify-preview.log'
    if (Test-Path -LiteralPath $previewLog) {
        Remove-Item -LiteralPath $previewLog -Force
    }

    $previewArgs = @(
        '-batchmode',
        '-quit',
        '-projectPath', "`"$Proj`"",
        '-executeMethod', 'WhereAreU.Editor.Backdrop.BackdropPreviewCapture.RunBatch',
        '-logFile', "`"$previewLog`""
    )

    $proc = Start-Process -FilePath $Unity -ArgumentList $previewArgs -Wait -PassThru -NoNewWindow
    $exitCode = $proc.ExitCode

    if (Test-LicenseFailure -LogPath $previewLog) {
        Write-StepResult -Status 'FAIL' -Step 'Preview' -Detail 'Unity batch mode failed on licensing. Open the project once in the Unity Editor and retry.'
        exit 1
    }

    $previewDir = Join-Path $LogsDir 'preview'
    $captured = if (Test-Path -LiteralPath $previewDir) {
        @(Get-ChildItem -LiteralPath $previewDir -Filter 'angkorwar_*.png')
    } else {
        @()
    }

    if ($exitCode -ne 0 -or $captured.Count -eq 0) {
        Write-StepResult -Status 'FAIL' -Step 'Preview' -Detail "exit=$exitCode, files=$($captured.Count), log=$previewLog"
        exit 1
    }

    Write-StepResult -Status 'PASS' -Step 'Preview' -Detail "files=$($captured.Count), dir=$previewDir"
}

exit 0
