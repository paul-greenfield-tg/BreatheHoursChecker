param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

$projectRoot = $PSScriptRoot
$projectPath = Join-Path $projectRoot "BreatheHoursChecker.csproj"
$artifactsPath = Join-Path $projectRoot "artifacts"
$publishPath = Join-Path $artifactsPath "publish"
$browserPath = Join-Path $artifactsPath "chromium"
$installerOutputPath = Join-Path $artifactsPath "installer"
$installerScript = Join-Path $projectRoot "installer\BreatheHoursChecker.iss"

[xml]$project = Get-Content -LiteralPath $projectPath
$appVersion = [string]$project.Project.PropertyGroup.Version
$playwrightPackage = $project.Project.ItemGroup.PackageReference |
    Where-Object { $_.Include -eq "Microsoft.Playwright" } |
    Select-Object -First 1
$playwrightVersion = [string]$playwrightPackage.Version

if ([string]::IsNullOrWhiteSpace($appVersion) -or [string]::IsNullOrWhiteSpace($playwrightVersion)) {
    throw "Could not read the app or Playwright version from BreatheHoursChecker.csproj."
}

$resolvedRoot = [IO.Path]::GetFullPath($projectRoot).TrimEnd('\') + '\'
$resolvedArtifacts = [IO.Path]::GetFullPath($artifactsPath).TrimEnd('\') + '\'
if (-not $resolvedArtifacts.StartsWith($resolvedRoot, [StringComparison]::OrdinalIgnoreCase)) {
    throw "The artifacts directory resolved outside the project workspace."
}

if (Test-Path -LiteralPath $artifactsPath) {
    Remove-Item -LiteralPath $artifactsPath -Recurse -Force
}

New-Item -ItemType Directory -Path $publishPath, $browserPath, $installerOutputPath -Force | Out-Null

dotnet publish $projectPath `
    --configuration $Configuration `
    --runtime win-x64 `
    --self-contained true `
    -p:PublishSingleFile=false `
    -p:SkipPlaywrightBrowserInstall=true `
    --output $publishPath

if ($LASTEXITCODE -ne 0) {
    throw "The self-contained application publish failed."
}

$previousBrowserPath = $env:PLAYWRIGHT_BROWSERS_PATH
$previousBrowserGc = $env:PLAYWRIGHT_SKIP_BROWSER_GC
try {
    $env:PLAYWRIGHT_BROWSERS_PATH = $browserPath
    $env:PLAYWRIGHT_SKIP_BROWSER_GC = "1"
    & pwsh -NoProfile -File (Join-Path $publishPath "playwright.ps1") install chromium

    if ($LASTEXITCODE -ne 0) {
        throw "The Playwright Chromium download failed."
    }
}
finally {
    $env:PLAYWRIGHT_BROWSERS_PATH = $previousBrowserPath
    $env:PLAYWRIGHT_SKIP_BROWSER_GC = $previousBrowserGc
}

[IO.File]::WriteAllText(
    (Join-Path $browserPath "breathe-playwright-version.txt"),
    $playwrightVersion)

# Playwright installs these helper tools for optional video recording and
# dependency diagnostics. This application uses neither feature.
Get-ChildItem -LiteralPath $browserPath -Directory -Force |
    Where-Object { $_.Name -like "ffmpeg-*" -or $_.Name -like "winldd-*" -or $_.Name -eq ".links" } |
    Remove-Item -Recurse -Force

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
    "/DPlaywrightVersion=$playwrightVersion" `
    "/DSourceDir=$publishPath" `
    "/DBrowserDir=$browserPath" `
    $installerScript

if ($LASTEXITCODE -ne 0) {
    throw "The Windows installer build failed."
}

$installerPath = Join-Path $installerOutputPath "BreatheHoursChecker-Setup-$appVersion.exe"
if (-not (Test-Path -LiteralPath $installerPath)) {
    throw "The installer compiler completed but the expected setup file was not found."
}

Write-Host "Installer created: $installerPath"
