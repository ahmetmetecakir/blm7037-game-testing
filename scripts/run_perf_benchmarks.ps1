param(
    [string]$UnityPath = "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe",
    [string]$Category = "Equivalence;BenchmarkSmoke;RegressionGate;BenchmarkMicro;BenchmarkMacro",
    [switch]$SkipAnalysis
)

$ErrorActionPreference = "Stop"

$RepoRoot = Split-Path -Parent $PSScriptRoot
$ProjectPath = Join-Path $RepoRoot "survivors-roguelike-kit"
$ResultsDir = Join-Path $RepoRoot "results"
$XmlPath = Join-Path $ResultsDir "nunit_perf_results.xml"
$LogPath = Join-Path $ResultsDir "unity_perf_run.log"
$CommandRecordPath = Join-Path $ResultsDir "last_run_command.txt"

if (-not (Test-Path $UnityPath)) {
    Write-Error "Unity Editor executable not found at '$UnityPath'. Pass -UnityPath explicitly."
    exit 1
}

if (-not (Test-Path $ProjectPath)) {
    Write-Error "Unity project path not found at '$ProjectPath'."
    exit 1
}

$lockFile = Join-Path $ProjectPath "Temp\UnityLockfile"
if (Test-Path $lockFile) {
    Write-Warning "This Unity project appears to be open in an interactive Editor (lockfile found: '$lockFile')."
    Write-Warning "Unity batchmode cannot lock the same Library folder while this project is open."
    Write-Warning "Close the Unity Editor for this project (without saving original .unity scenes) and re-run."
    exit 2
}

New-Item -ItemType Directory -Force -Path $ResultsDir | Out-Null

$unityArgs = @(
    "-batchmode",
    "-projectPath", $ProjectPath,
    "-runTests",
    "-testPlatform", "PlayMode",
    "-assemblyNames", "GameTests.Performance",
    "-testCategory", $Category,
    "-testResults", $XmlPath,
    "-logFile", $LogPath
)

$timestamp = (Get-Date).ToUniversalTime().ToString("o")
$recordedCommand = "`"$UnityPath`" $($unityArgs -join ' ')"
@(
    "TimestampUtc: $timestamp"
    "WorkingDirectory: $RepoRoot"
    "Command: $recordedCommand"
) | Set-Content -Path $CommandRecordPath -Encoding UTF8

Write-Host "Running GameTests.Performance (Category: $Category)..." -ForegroundColor Cyan
Write-Host "Command: $recordedCommand" -ForegroundColor DarkGray

$quotedArgs = @(
    "-batchmode",
    "-projectPath", "`"$ProjectPath`"",
    "-runTests",
    "-testPlatform", "PlayMode",
    "-assemblyNames", "GameTests.Performance",
    "-testCategory", "`"$Category`"",
    "-testResults", "`"$XmlPath`"",
    "-logFile", "`"$LogPath`""
)

$proc = Start-Process -FilePath $UnityPath -ArgumentList $quotedArgs -Wait -PassThru
$unityExit = $proc.ExitCode

if (Test-Path $XmlPath) {
    try {
        [xml]$nunit = Get-Content $XmlPath
        $runNode = $nunit."test-run"
        if ($runNode) {
            Write-Host ("NUnit Summary -> Total: {0}, Passed: {1}, Failed: {2}, Skipped: {3}, Result: {4}" -f `
                $runNode.total, $runNode.passed, $runNode.failed, $runNode.skipped, $runNode.result) -ForegroundColor Green
        }
    }
    catch {
        Write-Warning "Could not parse NUnit XML at '$XmlPath': $_"
    }
}
else {
    Write-Warning "NUnit results XML was not generated at '$XmlPath'. Check log: $LogPath"
}

if ($unityExit -ne 0) {
    Write-Error "Unity test runner exited with code $unityExit. See '$LogPath' for details."
    exit $unityExit
}

if (-not $SkipAnalysis) {
    $analysisScript = Join-Path $RepoRoot "analysis\analyze_performance.py"
    if (Test-Path $analysisScript) {
        Write-Host "Running Python statistical analysis & figure generation..." -ForegroundColor Cyan
        python $analysisScript
        if ($LASTEXITCODE -ne 0) {
            Write-Error "Python analysis script exited with code $LASTEXITCODE."
            exit $LASTEXITCODE
        }
    }
    else {
        Write-Warning "Analysis script not found at '$analysisScript'."
    }
}

Write-Host "Benchmark pipeline completed cleanly. Results directory: $ResultsDir" -ForegroundColor Green
