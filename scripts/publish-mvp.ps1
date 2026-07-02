# Publish WidgetDesk MVP package to artifacts/widgetdesk-mvp
$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$artifactsDir = Join-Path $repoRoot "artifacts"
$outputDir = Join-Path $artifactsDir "widgetdesk-mvp"

# Clean output directory
if (Test-Path $outputDir) {
    Remove-Item $outputDir -Recurse -Force
}

# Publish
$appProject = Join-Path (Join-Path (Join-Path $repoRoot "src") "WidgetDesk.App") "WidgetDesk.App.csproj"
dotnet publish $appProject `
    -c Release `
    -o $outputDir

Write-Host ""
Write-Host "MVP package published to: $outputDir"
Write-Host ""
Write-Host "Run: $outputDir\WidgetDesk.App.exe"
Write-Host "User config: %AppData%\WidgetDesk"
Write-Host "Use --user-data-dir <temp> to override config location"
Write-Host "Use --reset-user-config to reset to defaults"
Write-Host "Use --smoke-mvp-package to verify the package"
Write-Host ""
