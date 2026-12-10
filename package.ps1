param(
    [string]$InnoSetupCompiler,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist')
)
$ErrorActionPreference = 'Stop'

if (!$InnoSetupCompiler) {
    $fromPath = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($fromPath) { $InnoSetupCompiler = $fromPath.Source }
}
if (!$InnoSetupCompiler) {
    $roots = @($env:ProgramFiles, ${env:ProgramFiles(x86)}, (Join-Path $env:LOCALAPPDATA 'Programs'))
    foreach ($root in ($roots | Select-Object -Unique)) {
        if (!$root) { continue }
        foreach ($version in '7', '6') {
            $candidate = Join-Path $root "Inno Setup $version\ISCC.exe"
            if (Test-Path -LiteralPath $candidate) { $InnoSetupCompiler = $candidate; break }
        }
        if ($InnoSetupCompiler) { break }
    }
}
if (!$InnoSetupCompiler -or !(Test-Path -LiteralPath $InnoSetupCompiler -PathType Leaf)) {
    throw 'Install Inno Setup 6 or 7, or pass its ISCC.exe path with -InnoSetupCompiler.'
}
$InnoSetupCompiler = (Resolve-Path -LiteralPath $InnoSetupCompiler).Path
$stage = Join-Path ([IO.Path]::GetTempPath()) ('fijar-package-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
try {
    & (Join-Path $PSScriptRoot 'fijar-ventanas\build.ps1') -Destino $stage
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.md') -Destination $stage
    $docs = Join-Path $PSScriptRoot 'docs'
    if (Test-Path -LiteralPath $docs) { Copy-Item -LiteralPath $docs -Destination $stage -Recurse }
    $imageDir = Join-Path $stage 'docs\images'
    New-Item -ItemType Directory -Force $imageDir | Out-Null
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'docs\images\panel.png') -Destination $imageDir
    $license = Join-Path $PSScriptRoot 'LICENSE'
    if (Test-Path -LiteralPath $license) { Copy-Item -LiteralPath $license -Destination $stage }

    & $InnoSetupCompiler '/Qp' "/DPackageStage=$stage" "/O$stage" (Join-Path $PSScriptRoot 'installer.iss')
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed ($LASTEXITCODE)." }

    $setup = Join-Path $stage 'FijarVentanas-Setup-x64.exe'
    $portable = Join-Path $stage 'FijarVentanas-Portable-x64.zip'
    New-Item -ItemType File -Path (Join-Path $stage 'fijar-ventanas\portable.flag') | Out-Null
    $payload = Get-ChildItem -LiteralPath $stage | Where-Object FullName -ne $setup
    Compress-Archive -LiteralPath $payload.FullName -DestinationPath $portable -CompressionLevel Optimal

    New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
    Copy-Item -LiteralPath $setup, $portable -Destination $OutputDirectory -Force
    Get-Item -LiteralPath (Join-Path $OutputDirectory 'FijarVentanas-Setup-x64.exe'), (Join-Path $OutputDirectory 'FijarVentanas-Portable-x64.zip')
} finally {
    $resolvedStage = (Resolve-Path -LiteralPath $stage).Path
    if ((Split-Path -Parent $resolvedStage) -eq (Get-Item ([IO.Path]::GetTempPath())).FullName.TrimEnd('\') -and (Split-Path -Leaf $resolvedStage) -like 'fijar-package-*') {
        Remove-Item -LiteralPath $resolvedStage -Recurse -Force
    }
}
