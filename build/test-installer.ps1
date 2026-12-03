# Installs the packaged app for the current user and checks that the installed copy opens.
param([Parameter(Mandatory)] [string] $PackageDirectory)

$ErrorActionPreference = 'Stop'

$setup = Get-Item (Join-Path $PackageDirectory '*-setup.exe')
$installer = Start-Process $setup.FullName -ArgumentList '--silent' -PassThru

# Start-Process -Wait would also wait for the app if the installer opened it. Reading the handle keeps the exit code.
$null = $installer.Handle
$installer.WaitForExit()

if ($installer.ExitCode -ne 0) {
    throw "The installer failed with exit code $($installer.ExitCode)"
}

& (Join-Path $PSScriptRoot 'smoke-test.ps1') -AppDirectory (Join-Path $env:LOCALAPPDATA 'RailworksForge/current')
