$ErrorActionPreference = "Stop"

$dotnet = "dotnet"
$localDotnet = "C:\tmp\dotnet-sdk\dotnet.exe"
if (Test-Path $localDotnet) {
  $dotnet = $localDotnet
}

$env:DOTNET_CLI_HOME = Join-Path $PSScriptRoot ".dotnet-home"
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

& $dotnet restore ".\src\AmbientGoals\AmbientGoals.csproj" -r win-x64

& $dotnet publish ".\src\AmbientGoals\AmbientGoals.csproj" `
  -c Release `
  -r win-x64 `
  --self-contained true `
  --no-restore `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -o ".\dist\SilentProgress"

Write-Host "Published to .\dist\SilentProgress"
