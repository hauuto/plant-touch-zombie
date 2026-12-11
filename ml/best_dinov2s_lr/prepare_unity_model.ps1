param(
    [string]$Python = 'python',
    [string]$BackboneRevision = 'ed25f3a31f01632728cabb09d1542f84ab7b0056',
    [string]$Model = (Join-Path $PSScriptRoot 'final19_dinov2s_lr.joblib')
)

$ErrorActionPreference = 'Stop'
$repoRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$venvPython = Join-Path $repoRoot '.venv/Scripts/python.exe'
$cacheRoot = Join-Path $repoRoot '.utmp/ai'
$staging = Join-Path $cacheRoot 'model'
$targetRoot = Join-Path $repoRoot 'unity/Assets/Models'
foreach ($directory in @($staging, (Join-Path $cacheRoot 'Temp'), $targetRoot)) {
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
}

$environment = @{
    TEMP = (Join-Path $cacheRoot 'Temp')
    TMP = (Join-Path $cacheRoot 'Temp')
    HF_HOME = (Join-Path $cacheRoot 'huggingface')
    HF_HUB_DISABLE_PROGRESS_BARS = '1'
    HF_HUB_DISABLE_SYMLINKS_WARNING = '1'
    HF_HUB_DISABLE_TELEMETRY = '1'
    OMP_NUM_THREADS = '4'
    MKL_NUM_THREADS = '4'
}
$previous = @{}
try {
    foreach ($name in $environment.Keys) {
        $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
        [Environment]::SetEnvironmentVariable($name, $environment[$name], 'Process')
    }
    if (-not (Test-Path -LiteralPath $venvPython)) {
        & $Python -m venv (Join-Path $repoRoot '.venv')
        if ($LASTEXITCODE -ne 0) { throw 'Could not create the project Python environment.' }
    }
    & $venvPython -m pip install --disable-pip-version-check --progress-bar off `
        --cache-dir (Join-Path $repoRoot '.utmp/pip-cache') `
        --only-binary=:all: -r (Join-Path $PSScriptRoot 'requirements-unity-export.lock.txt')
    if ($LASTEXITCODE -ne 0) { throw 'Dependency installation failed.' }

    $exportOutput = Join-Path $cacheRoot 'export.stdout.log'
    $exportErrors = Join-Path $cacheRoot 'export.stderr.log'
    $resolvedModel = if ([System.IO.Path]::IsPathRooted($Model)) { $Model } else { Join-Path $PSScriptRoot $Model }
    $exportProcess = Start-Process -FilePath $venvPython -WindowStyle Hidden -Wait -PassThru -ArgumentList @(
        ('"' + (Join-Path $PSScriptRoot 'export_onnx.py') + '"'),
        '--model', ('"' + $resolvedModel + '"'),
        '--out', ('"' + (Join-Path $staging 'symbol_dinov2s.onnx') + '"'),
        '--backbone-revision', $BackboneRevision
    ) -RedirectStandardOutput $exportOutput -RedirectStandardError $exportErrors
    Get-Content -LiteralPath $exportOutput
    if ($exportProcess.ExitCode -ne 0) {
        Get-Content -LiteralPath $exportErrors | Write-Warning
        throw 'ONNX export or numerical validation failed.'
    }

    $modelMeta = Join-Path $targetRoot 'symbol_dinov2s.onnx.meta'
    if (-not (Test-Path -LiteralPath $modelMeta)) {
        # Preserve the asset GUID already referenced by Gameplay.unity.
        $metaText = @'
fileFormatVersion: 2
guid: aa52848f7bf4db94c8d8fe884483e55b
ScriptedImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 2
  userData:
  assetBundleName:
  assetBundleVariant:
  script: {fileID: 11500000, guid: f22407ba6b4157b4a93d0a670bd3dd57, type: 3}
  dynamicDimConfigs: []
'@
        [System.IO.File]::WriteAllText($modelMeta, $metaText + "`n", [System.Text.UTF8Encoding]::new($false))
    }
    # Swap a completed model into Assets so Unity cannot import a partially copied file.
    $candidate = Join-Path $staging 'install.onnx'
    Copy-Item -LiteralPath (Join-Path $staging 'symbol_dinov2s.onnx') -Destination $candidate
    $target = Join-Path $targetRoot 'symbol_dinov2s.onnx'
    if (Test-Path -LiteralPath $target) { [System.IO.File]::Replace($candidate, $target, (Join-Path $staging 'previous-installed.onnx')) }
    else { [System.IO.File]::Move($candidate, $target) }
    Copy-Item -LiteralPath (Join-Path $staging 'symbol_dinov2s.meta.json') -Destination (Join-Path $targetRoot 'symbol_dinov2s.meta.json')
    Write-Output "Ready: $target"
    Write-Output 'In Unity: PlantTouchZombie > Prepare AI Recognition, then open Gameplay and press Play.'
}
finally {
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process') }
}
