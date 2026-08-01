$ErrorActionPreference = "Stop"

$repoRoot = $PSScriptRoot
$projectPath = Join-Path $repoRoot "src\AmbientGoals\AmbientGoals.csproj"
$manifestPath = Join-Path $repoRoot "src\AmbientGoals\Packaging\Store\AppxManifest.xml"
$assetsPath = Join-Path $repoRoot "src\AmbientGoals\Packaging\Store\Assets"
$storeRoot = Join-Path $repoRoot "dist\Store"
$publishDirectory = Join-Path $storeRoot "publish"
$stagingDirectory = Join-Path $storeRoot "staging"
$validationDirectory = Join-Path $storeRoot "validation"
$symbolStagingDirectory = Join-Path $storeRoot "symbol-staging"
$uploadStagingDirectory = Join-Path $storeRoot "upload-staging"

$packageBaseName = "SilentProgress_0.1.0.0_x64"
$packagePath = Join-Path $storeRoot "$packageBaseName.msix"
$symbolsPath = Join-Path $storeRoot "$packageBaseName.appxsym"
$uploadPath = Join-Path $storeRoot "$packageBaseName.msixupload"

function Assert-StoreSubdirectory {
  param([Parameter(Mandatory = $true)][string]$Path)

  $storeRootFull = [System.IO.Path]::GetFullPath($storeRoot).TrimEnd('\') + '\'
  $pathFull = [System.IO.Path]::GetFullPath($Path).TrimEnd('\') + '\'
  if (-not $pathFull.StartsWith($storeRootFull, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "Refusing to remove a path outside the Store output directory: $Path"
  }
}

function Reset-GeneratedDirectory {
  param([Parameter(Mandatory = $true)][string]$Path)

  Assert-StoreSubdirectory -Path $Path
  if (Test-Path -LiteralPath $Path) {
    Remove-Item -LiteralPath $Path -Recurse -Force
  }

  New-Item -ItemType Directory -Path $Path -Force | Out-Null
}

function Invoke-Checked {
  param(
    [Parameter(Mandatory = $true)][string]$Executable,
    [Parameter(Mandatory = $true)][string[]]$Arguments
  )

  & $Executable @Arguments
  if ($LASTEXITCODE -ne 0) {
    throw "$Executable failed with exit code $LASTEXITCODE."
  }
}

$dotnet = "dotnet"
$localDotnet = "C:\tmp\dotnet-sdk\dotnet.exe"
if (Test-Path -LiteralPath $localDotnet) {
  $dotnet = $localDotnet
}

$windowsKitsBin = Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\bin"
$makeAppx = Get-ChildItem -LiteralPath $windowsKitsBin -Directory |
  Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' } |
  Sort-Object { [version]$_.Name } -Descending |
  ForEach-Object {
    $candidate = Join-Path $_.FullName "x64\makeappx.exe"
    if (Test-Path -LiteralPath $candidate) {
      Get-Item -LiteralPath $candidate
    }
  } |
  Select-Object -First 1

if ($null -eq $makeAppx) {
  throw "MakeAppx.exe was not found in the installed Windows SDK."
}

if (-not (Test-Path -LiteralPath $manifestPath)) {
  throw "Store manifest not found: $manifestPath"
}

if (-not (Test-Path -LiteralPath $assetsPath)) {
  throw "Store assets not found: $assetsPath"
}

$env:DOTNET_CLI_HOME = Join-Path $repoRoot ".dotnet-home"
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

New-Item -ItemType Directory -Path $storeRoot -Force | Out-Null
Reset-GeneratedDirectory -Path $publishDirectory
Reset-GeneratedDirectory -Path $stagingDirectory
Reset-GeneratedDirectory -Path $validationDirectory
Reset-GeneratedDirectory -Path $symbolStagingDirectory
Reset-GeneratedDirectory -Path $uploadStagingDirectory

foreach ($artifact in @($packagePath, $symbolsPath, $uploadPath)) {
  if (Test-Path -LiteralPath $artifact) {
    Remove-Item -LiteralPath $artifact -Force
  }
}

Invoke-Checked -Executable $dotnet -Arguments @(
  "restore",
  $projectPath,
  "-r",
  "win-x64"
)

Invoke-Checked -Executable $dotnet -Arguments @(
  "publish",
  $projectPath,
  "-c",
  "Release",
  "-r",
  "win-x64",
  "--self-contained",
  "true",
  "--no-restore",
  "-p:PublishSingleFile=false",
  "-p:DebugType=portable",
  "-p:DebugSymbols=true",
  "-o",
  $publishDirectory
)

Copy-Item -Path (Join-Path $publishDirectory "*") -Destination $stagingDirectory -Recurse -Force
Get-ChildItem -LiteralPath $stagingDirectory -Filter "*.pdb" -Recurse |
  Remove-Item -Force

Copy-Item -LiteralPath $manifestPath -Destination (Join-Path $stagingDirectory "AppxManifest.xml") -Force
$stagedAssets = Join-Path $stagingDirectory "Assets"
New-Item -ItemType Directory -Path $stagedAssets -Force | Out-Null
Copy-Item -Path (Join-Path $assetsPath "*") -Destination $stagedAssets -Force

$stagedExecutable = Join-Path $stagingDirectory "SilentProgress.exe"
if (-not (Test-Path -LiteralPath $stagedExecutable)) {
  throw "Published executable not found: $stagedExecutable"
}

Invoke-Checked -Executable $makeAppx.FullName -Arguments @(
  "pack",
  "/d",
  $stagingDirectory,
  "/p",
  $packagePath,
  "/o"
)

Invoke-Checked -Executable $makeAppx.FullName -Arguments @(
  "unpack",
  "/p",
  $packagePath,
  "/d",
  $validationDirectory,
  "/o"
)

$validatedManifestPath = Join-Path $validationDirectory "AppxManifest.xml"
if (-not (Test-Path -LiteralPath $validatedManifestPath)) {
  throw "Package validation failed: AppxManifest.xml was not found after unpacking."
}

[xml]$validatedManifest = Get-Content -LiteralPath $validatedManifestPath -Raw
$namespaceManager = [System.Xml.XmlNamespaceManager]::new($validatedManifest.NameTable)
$namespaceManager.AddNamespace("f", "http://schemas.microsoft.com/appx/manifest/foundation/windows10")
$namespaceManager.AddNamespace("desktop", "http://schemas.microsoft.com/appx/manifest/desktop/windows10")
$namespaceManager.AddNamespace("rescap", "http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities")

$identity = $validatedManifest.SelectSingleNode("/f:Package/f:Identity", $namespaceManager)
if ($identity.Name -ne "heynoke.SilentProgress" -or
    $identity.Publisher -ne "CN=379A3AFD-5AB8-4375-B0FB-8033ABB9BF14" -or
    $identity.Version -ne "0.1.0.0" -or
    $identity.ProcessorArchitecture -ne "x64") {
  throw "The packaged manifest identity does not match the Partner Center identity."
}

$publisherDisplayName = $validatedManifest.SelectSingleNode(
  "/f:Package/f:Properties/f:PublisherDisplayName",
  $namespaceManager)
$displayName = $validatedManifest.SelectSingleNode(
  "/f:Package/f:Properties/f:DisplayName",
  $namespaceManager)
$application = $validatedManifest.SelectSingleNode(
  "/f:Package/f:Applications/f:Application",
  $namespaceManager)
$startupTask = $validatedManifest.SelectSingleNode(
  "/f:Package/f:Applications/f:Application/f:Extensions/desktop:Extension[@Category='windows.startupTask']/desktop:StartupTask",
  $namespaceManager)
$fullTrustCapability = $validatedManifest.SelectSingleNode(
  "/f:Package/f:Capabilities/rescap:Capability[@Name='runFullTrust']",
  $namespaceManager)

if ($publisherDisplayName.InnerText -ne "heynoke" -or
    $displayName.InnerText -ne "Silent Progress" -or
    $application.Executable -ne "SilentProgress.exe" -or
    $application.EntryPoint -ne "Windows.FullTrustApplication" -or
    $null -eq $startupTask -or
    $startupTask.TaskId -ne "SilentProgressStartup" -or
    $startupTask.DisplayName -ne "Silent Progress" -or
    $startupTask.Enabled -ne "false" -or
    $null -eq $fullTrustCapability) {
  throw "The packaged manifest is missing required Store identity, startup, or full-trust declarations."
}

$symbolFiles = Get-ChildItem -LiteralPath $publishDirectory -Filter "*.pdb" -Recurse
if ($symbolFiles.Count -eq 0) {
  throw "No PDB files were produced for the Store symbol package."
}

foreach ($symbolFile in $symbolFiles) {
  Copy-Item -LiteralPath $symbolFile.FullName -Destination $symbolStagingDirectory -Force
}

$symbolsZip = Join-Path $storeRoot "$packageBaseName.appxsym.zip"
Compress-Archive -Path (Join-Path $symbolStagingDirectory "*") -DestinationPath $symbolsZip -Force
Move-Item -LiteralPath $symbolsZip -Destination $symbolsPath -Force

Copy-Item -LiteralPath $packagePath -Destination $uploadStagingDirectory -Force
Copy-Item -LiteralPath $symbolsPath -Destination $uploadStagingDirectory -Force
$uploadZip = Join-Path $storeRoot "$packageBaseName.msixupload.zip"
Compress-Archive -Path (Join-Path $uploadStagingDirectory "*") -DestinationPath $uploadZip -Force
Move-Item -LiteralPath $uploadZip -Destination $uploadPath -Force

Add-Type -AssemblyName System.IO.Compression.FileSystem
$uploadArchive = [System.IO.Compression.ZipFile]::OpenRead($uploadPath)
try {
  $uploadEntries = $uploadArchive.Entries.Name
  if ($uploadEntries -notcontains "$packageBaseName.msix" -or
      $uploadEntries -notcontains "$packageBaseName.appxsym") {
    throw "The Store upload archive does not contain both the MSIX and symbol package."
  }
}
finally {
  $uploadArchive.Dispose()
}

Write-Host "Store package validated: $packagePath"
Write-Host "Partner Center upload artifact: $uploadPath"
