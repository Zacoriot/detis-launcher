# Builds DetisLauncher.exe into the Launcher folder (one level up).
# Publishes to a temp folder first: publishing straight into a parent of this
# source folder makes the SDK drop the XAML pages from the build.
$ErrorActionPreference = 'Stop'
$out = Join-Path $env:TEMP 'DetisLauncherPublish'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish "$PSScriptRoot\DetisLauncher.csproj" -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:DebugType=none -o $out
Get-Process DetisLauncher -ErrorAction SilentlyContinue | ForEach-Object { $_.Kill(); $_.WaitForExit(5000) }
Copy-Item "$out\DetisLauncher.exe" (Join-Path $PSScriptRoot '..\DetisLauncher.exe') -Force
Write-Host 'Published to' (Resolve-Path (Join-Path $PSScriptRoot '..\DetisLauncher.exe'))
