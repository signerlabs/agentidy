# Builds a release of AgenTidy for Windows: publishes the app with .NET and the Windows App SDK
# inside, packs it with Velopack into an installer and update packages, and checks the result.
# Run it with PowerShell 7 on Windows. It needs the .NET SDK named in global.json.
#
#   scripts\release.ps1 [-Version 0.1.3] [-Feed https://agentidy.app/download/win/]
#
# The files end up in out\release:
#   AgenTidy-<version>-Setup.exe             the installer
#   AgenTidy-<version>-full.nupkg            the whole version, for updates
#   AgenTidy-<version>-delta.nupkg           what changed since the last one, if there was one
#   releases.win.json                        the feed that installed copies read
#   release.json                             what was built, with sizes and checksums
#
#   -SignFile <metadata.json>   signs with Microsoft Artifact Signing. The file names the endpoint, the
#                               account and the certificate profile. The sign-in comes from the
#                               environment: AZURE_TENANT_ID, AZURE_CLIENT_ID and AZURE_CLIENT_SECRET.
#                               Without it nothing is signed, which is fine for trying things out.
#   -PreviousFeed <url>|none    where the last release is, for the delta. The feed itself by default.
#   -PackId <name>              installs next to the real one instead of over it, for tests.
param(
  [string]$Version = '',
  [string]$Feed = 'https://agentidy.app/download/win/',
  [string]$PreviousFeed = '',
  [string]$SignFile = '',
  [string]$PackId = 'AgenTidy'
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$Root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$Out = Join-Path $Root 'out'
$App = Join-Path $Out 'app'
$Packed = Join-Path $Out 'packed'
$Result = Join-Path $Out 'release'
[xml]$packages = Get-Content (Join-Path $Root 'Directory.Packages.props')
$vpkVersion = ($packages.Project.ItemGroup.PackageVersion | Where-Object Include -eq 'Velopack').Version
if (-not $Version) { $Version = ([xml](Get-Content (Join-Path $Root 'Directory.Build.props'))).Project.PropertyGroup.Version }
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "'$Version' is not a version like 1.2.3" }
if (-not $Feed.EndsWith('/')) { $Feed += '/' }
if (-not $PreviousFeed) { $PreviousFeed = $Feed }

function Step([string]$Text) { "`n== $Text" }
function Run([string]$What, [scriptblock]$Command) {
  & $Command
  if ($LASTEXITCODE -ne 0) { throw "$What failed ($LASTEXITCODE)" }
}
function Sha256([string]$Path) { (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }
function Describe([string]$Name) {
  $path = Join-Path $Result $Name
  [ordered]@{ file = $Name; size = (Get-Item -LiteralPath $path).Length; sha256 = (Sha256 $path) }
}

foreach ($folder in $App, $Packed, $Result) {
  if (Test-Path $folder) { Remove-Item -Recurse -Force $folder }
  New-Item -ItemType Directory -Force $folder | Out-Null
}

Step "Publish AgenTidy $Version"
Push-Location $Root
try {
  Run 'dotnet publish' {
    dotnet publish src\AgenTidy.App\AgenTidy.App.csproj -c Release -r win-x64 --self-contained -nologo -v:minimal `
      "-p:Version=$Version" "-p:UpdateFeed=$Feed" -p:ContinuousIntegrationBuild=true -o $App
  }
} finally { Pop-Location }
$exe = Join-Path $App 'AgenTidy.exe'
# Without the app's own resources the first window fails.
foreach ($file in $exe, (Join-Path $App 'AgenTidy.pri')) { if (-not (Test-Path $file)) { throw "the build has no $(Split-Path $file -Leaf)" } }
if (-not (Get-Item $exe).VersionInfo.ProductVersion.StartsWith($Version)) { throw 'the build has another version' }
Get-ChildItem $App -Recurse -Filter *.pdb | Remove-Item
# WinUI brings its own few words in 86 languages. The app is in English.
Get-ChildItem $App -Directory | Where-Object { $_.Name -match '^[a-z]{2,3}(-[A-Za-z]+)+$' -and $_.Name -ne 'en-us' } | Remove-Item -Recurse -Force

# The licenses of what travels with the app, from the packages it was built with.
$licenses = New-Item -ItemType Directory -Force (Join-Path $App 'licenses')
Copy-Item (Join-Path $Root '..\LICENSE') (Join-Path $licenses 'AgenTidy.txt')
$cache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget\packages' }
$dotnet = ((Get-Content (Join-Path $App 'AgenTidy.runtimeconfig.json') -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks | Where-Object name -eq 'Microsoft.NETCore.App').version
$winui = ($packages.Project.ItemGroup.PackageVersion | Where-Object Include -eq 'Microsoft.WindowsAppSDK.WinUI').Version
$mvvm = ($packages.Project.ItemGroup.PackageVersion | Where-Object Include -eq 'CommunityToolkit.Mvvm').Version
$notices = [ordered]@{
  'dotnet.txt'           = "microsoft.netcore.app.runtime.win-x64\$dotnet\LICENSE.TXT"
  'dotnet-notices.txt'   = "microsoft.netcore.app.runtime.win-x64\$dotnet\THIRD-PARTY-NOTICES.TXT"
  'WindowsAppSDK.txt'    = "microsoft.windowsappsdk.winui\$winui\license.txt"
  'WindowsAppSDK-notices.txt' = "microsoft.windowsappsdk.winui\$winui\NOTICE.txt"
  'CommunityToolkit.txt' = "communitytoolkit.mvvm\$mvvm\License.md"
}
foreach ($name in $notices.Keys) { Copy-Item (Join-Path $cache $notices[$name]) (Join-Path $licenses $name) }

Step "Pack with Velopack $vpkVersion"
$tools = Join-Path $Out 'tools'
$vpk = Join-Path $tools 'vpk.exe'
if (-not (Test-Path $vpk) -or -not (& dotnet tool list --tool-path $tools | Select-String -SimpleMatch $vpkVersion)) {
  if (Test-Path $tools) { Remove-Item -Recurse -Force $tools }
  Run 'installing vpk' { dotnet tool install vpk --version $vpkVersion --tool-path $tools | Out-Null }
}
if ($PreviousFeed -ne 'none') {
  Run 'getting the last release' { & $vpk --skip-updates download http --url $PreviousFeed --channel win -o $Packed --allowEmptyChannel }
}
$pack = @('--skip-updates', 'pack', '--packId', $PackId, '--packVersion', $Version, '--packDir', $App, '--mainExe', 'AgenTidy.exe',
  '--packTitle', $(if ($PackId -eq 'AgenTidy') { 'AgenTidy' } else { "AgenTidy ($PackId)" }), '--packAuthors', 'Signer Labs',
  '--icon', (Join-Path $Root 'src\AgenTidy.App\Assets\AgenTidy.ico'), '--runtime', 'win-x64', '--channel', 'win', '--outputDir', $Packed, '--noPortable')
if ($SignFile) { $pack += @('--azureTrustedSignFile', $SignFile) }
Run 'vpk pack' { & $vpk @pack }

Step 'Check'
$full = "$PackId-$Version-full.nupkg"
$setup = "$PackId-$Version-Setup.exe"
Copy-Item (Join-Path $Packed "$PackId-win-Setup.exe") (Join-Path $Result $setup)
Copy-Item (Join-Path $Packed $full), (Join-Path $Packed 'releases.win.json') $Result
$files = @($full)
$delta = "$PackId-$Version-delta.nupkg"
if (Test-Path (Join-Path $Packed $delta)) {
  Copy-Item (Join-Path $Packed $delta) $Result
  $files += $delta
}
# The app inside the package has to be signed too, not only the installer around it.
$inside = Join-Path $Out 'inside'
if (Test-Path $inside) { Remove-Item -Recurse -Force $inside }
[IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $Result $full), $inside)
$programs = @(Get-Item (Join-Path $Result $setup)) + @(Get-ChildItem $inside -Recurse -Include 'AgenTidy.exe', 'AgenTidy.dll', 'AgenTidy.Core.dll')
$signed = $true
foreach ($program in $programs) {
  $signature = Get-AuthenticodeSignature -LiteralPath $program.FullName
  "   $($program.Name): $($signature.Status) $($signature.SignerCertificate.Subject)"
  if ($signature.Status -ne 'Valid') { $signed = $false }
}
Remove-Item -Recurse -Force $inside
if ($SignFile -and -not $signed) { throw 'not everything is signed' }

[ordered]@{
  version  = $Version
  packId   = $PackId
  feed     = $Feed
  date     = (Get-Date -Format 'yyyy-MM-dd')
  signed   = $signed
  setup    = Describe $setup
  packages = @($files | ForEach-Object { Describe $_ })
  releases = Describe 'releases.win.json'
} | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $Result 'release.json') -Encoding utf8NoBOM
"   installer $('{0:N1} MB' -f ((Get-Item (Join-Path $Result $setup)).Length / 1MB)), installed $('{0:N1} MB' -f ((Get-ChildItem $App -Recurse -File | Measure-Object Length -Sum).Sum / 1MB)), signed: $signed"
"   in $Result"
