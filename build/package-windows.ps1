# Packages the published Windows app as an installer, a portable zip and the files installed copies update from. An
# earlier version's full package in the output folder is used to build a smaller update from that version.
param(
    [Parameter(Mandatory)] [string] $AppDirectory,
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $OutputDirectory
)

$ErrorActionPreference = 'Stop'

$id = 'RailworksForge'
$name = "railworks-forge-$Version-win-x64"
$icon = Join-Path $PSScriptRoot '../src/RailworksForge/railworks-forge.ico'

$options = @(
    '--packId', $id
    '--packVersion', $Version
    '--packDir', $AppDirectory
    '--packTitle', 'Railworks Forge'
    '--packAuthors', 'Joel Crosby'
    '--mainExe', 'RailworksForge.exe'
    '--icon', $icon
    '--runtime', 'win-x64'
    '--outputDir', $OutputDirectory
)

# The directive only matters when trying this out on Linux.
dotnet vpk '[win]' pack @options

if ($LASTEXITCODE -ne 0) {
    throw "vpk failed with exit code $LASTEXITCODE"
}

Move-Item (Join-Path $OutputDirectory "$id-win-Setup.exe") (Join-Path $OutputDirectory "$name-setup.exe")
Move-Item (Join-Path $OutputDirectory "$id-win-Portable.zip") (Join-Path $OutputDirectory "$name.zip")

# The app looks for each listed package in the release the list came from, so earlier versions must not be listed.
$feedPath = Join-Path $OutputDirectory 'releases.win.json'
$feed = Get-Content $feedPath -Raw | ConvertFrom-Json
$feed.Assets = @($feed.Assets | Where-Object Version -EQ $Version)
$feed | ConvertTo-Json -Depth 5 | Set-Content $feedPath

Get-ChildItem $OutputDirectory -Filter '*.nupkg' | Where-Object Name -NotIn $feed.Assets.FileName | Remove-Item
Remove-Item (Join-Path $OutputDirectory 'RELEASES'), (Join-Path $OutputDirectory 'assets.win.json') -ErrorAction SilentlyContinue
