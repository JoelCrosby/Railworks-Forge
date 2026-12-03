# Opens the published Windows app and checks that its window appears and stays open. Native AOT can build cleanly and
# still fail at startup, which no unit test would show.
param([Parameter(Mandatory)] [string] $AppDirectory)

$ErrorActionPreference = 'Stop'

$env:RAILWORKS_FORGE_DISABLE_UPDATES = '1'

$executable = Join-Path (Resolve-Path $AppDirectory) 'RailworksForge.exe'
$configuration = Join-Path $HOME '.config\RailworksForge'
$logs = Join-Path $configuration 'logs'
$crashes = Join-Path $configuration 'crashes'

function Test-Launch([string] $Name, [string[]] $Arguments = @(), [string] $ExpectedTitle, [string] $ExpectedLog) {
    Write-Host "Launching: $Name"

    $start = @{ FilePath = $executable; PassThru = $true }

    if ($Arguments.Count -gt 0) {
        $start.ArgumentList = $Arguments
    }

    $process = Start-Process @start
    $deadline = (Get-Date).AddSeconds(60)

    while (-not $process.HasExited -and $process.MainWindowHandle -eq 0 -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 500
        $process.Refresh()
    }

    $hasWindow = -not $process.HasExited -and $process.MainWindowHandle -ne 0

    # Long enough for the first page to load and draw.
    Start-Sleep -Seconds 8
    $process.Refresh()

    $stayedOpen = -not $process.HasExited
    $title = if ($stayedOpen) { $process.MainWindowTitle }

    Get-Process RailworksForge -ErrorAction SilentlyContinue | Stop-Process -Force
    $process.WaitForExit()

    $problems = @(Get-ChildItem $logs -Filter '*.log' -ErrorAction SilentlyContinue | Select-String -Pattern '\[(ERR|FTL)\]')
    $reports = @(Get-ChildItem $crashes -Filter 'crash-*.txt' -ErrorAction SilentlyContinue)

    if (-not $hasWindow -or -not $stayedOpen -or $problems.Count -gt 0 -or $reports.Count -gt 0) {
        $problems | ForEach-Object { Write-Host $_.Line }
        $reports | ForEach-Object { Get-Content $_.FullName | Write-Host }

        throw "$Name failed (window: $hasWindow, stayed open: $stayedOpen, errors: $($problems.Count), crashes: $($reports.Count))"
    }

    # A fallback page also opens a window, so each launch proves it reached the one it is named after.
    if ($title -ne $ExpectedTitle) {
        throw "$Name opened '$title' instead of '$ExpectedTitle'"
    }

    if ($ExpectedLog -and -not (Get-ChildItem $logs -Filter '*.log' | Select-String -SimpleMatch $ExpectedLog)) {
        throw "$Name did not log '$ExpectedLog'"
    }
}

Test-Launch 'first run without the game' -ExpectedTitle 'Railworks Forge'

$game = Join-Path ([IO.Path]::GetTempPath()) 'RailWorks'
$route = Join-Path $game 'Content\Routes\00000000-0000-0000-0000-000000000001'

New-Item -ItemType Directory -Force (Join-Path $game 'Assets'), $route, $configuration | Out-Null

@'
<?xml version="1.0" encoding="utf-8"?>
<cRouteProperties xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0" d:id="1">
    <DisplayName>
        <Localisation-cUserLocalisedString>
            <English d:type="cDeltaString">Smoke Test</English>
        </Localisation-cUserLocalisedString>
    </DisplayName>
</cRouteProperties>
'@ | Set-Content (Join-Path $route 'RouteProperties.xml')

@{ GameDirectoryPath = $game; Language = 'en-GB'; Theme = 'System'; UseInternalSerz = $true } |
    ConvertTo-Json |
    Set-Content (Join-Path $configuration 'settings.json')

Test-Launch 'routes page with a game folder' -ExpectedTitle 'Railworks Forge' -ExpectedLog 'watching scenario database for changes'

$report = Join-Path ([IO.Path]::GetTempPath()) 'smoke-test-report.txt'
Set-Content $report 'IOException: smoke test'

Test-Launch 'crash report window' @('--crash-report', $report) -ExpectedTitle 'Railworks Forge stopped unexpectedly'

Write-Host 'The app launched every time.'
