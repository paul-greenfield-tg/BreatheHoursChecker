param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

$projectRoot = $PSScriptRoot
$projectPath = Join-Path $projectRoot "BreatheHoursChecker.csproj"
$artifactsPath = Join-Path $projectRoot "artifacts"
$publishPath = Join-Path $artifactsPath "publish"
$installerOutputPath = Join-Path $artifactsPath "installer"
$portableOutputPath = Join-Path $artifactsPath "portable"
$installerScript = Join-Path $projectRoot "installer\BreatheHoursChecker.iss"

[xml]$project = Get-Content -LiteralPath $projectPath
$appVersion = [string]$project.Project.PropertyGroup.Version

if ([string]::IsNullOrWhiteSpace($appVersion)) {
    throw "Could not read the app version from BreatheHoursChecker.csproj."
}

$resolvedRoot = [IO.Path]::GetFullPath($projectRoot).TrimEnd('\') + '\'
$resolvedArtifacts = [IO.Path]::GetFullPath($artifactsPath).TrimEnd('\') + '\'
if (-not $resolvedArtifacts.StartsWith($resolvedRoot, [StringComparison]::OrdinalIgnoreCase)) {
    throw "The artifacts directory resolved outside the project workspace."
}

if (Test-Path -LiteralPath $artifactsPath) {
    Remove-Item -LiteralPath $artifactsPath -Recurse -Force
}

New-Item -ItemType Directory -Path $publishPath, $installerOutputPath, $portableOutputPath -Force | Out-Null

dotnet publish $projectPath `
    --configuration $Configuration `
    --runtime win-x64 `
    --self-contained true `
    -p:PublishSingleFile=false `
    --output $publishPath

if ($LASTEXITCODE -ne 0) {
    throw "The self-contained application publish failed."
}

$innoCompilerCommand = Get-Command "iscc.exe" -ErrorAction SilentlyContinue
$innoCompilerPath = if ($innoCompilerCommand) { $innoCompilerCommand.Source } else { $null }

if (-not $innoCompilerPath) {
    $innoCompilerCandidates = @(
        (Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::LocalApplicationData)) "Programs\Inno Setup 6\ISCC.exe"),
        (Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::ProgramFilesX86)) "Inno Setup 6\ISCC.exe")
    )

    $innoCompilerPath = $innoCompilerCandidates |
        Where-Object { Test-Path -LiteralPath $_ } |
        Select-Object -First 1
}

if (-not $innoCompilerPath) {
    throw "Inno Setup 6 was not found. Install it with: winget install --id JRSoftware.InnoSetup -e"
}

& $innoCompilerPath `
    "/DAppVersion=$appVersion" `
    "/DSourceDir=$publishPath" `
    $installerScript

if ($LASTEXITCODE -ne 0) {
    throw "The Windows installer build failed."
}

$installerPath = Join-Path $installerOutputPath "BreatheHoursChecker-Setup-$appVersion.exe"
if (-not (Test-Path -LiteralPath $installerPath)) {
    throw "The installer compiler completed but the expected setup file was not found."
}

dotnet publish $projectPath `
    --configuration $Configuration `
    --runtime win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:IncludeAllContentForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    --output $portableOutputPath

if ($LASTEXITCODE -ne 0) {
    throw "The portable single-file application publish failed."
}

$publishedPortablePath = Join-Path $portableOutputPath "BreatheHoursChecker.exe"
$portablePath = Join-Path $portableOutputPath "BreatheHoursChecker-Portable-$appVersion.exe"
if (-not (Test-Path -LiteralPath $publishedPortablePath)) {
    throw "The single-file publish completed but the expected executable was not found."
}

Move-Item -LiteralPath $publishedPortablePath -Destination $portablePath

Write-Host "Installer created: $installerPath"
Write-Host "Portable executable created: $portablePath"
