[![.NET Core Desktop](https://github.com/JoelCrosby/Railworks-Forge/actions/workflows/dotnet-desktop.yml/badge.svg)](https://github.com/JoelCrosby/Railworks-Forge/actions/workflows/dotnet-desktop.yml)

# Railworks Forge

A desktop app for managing Train Simulator (RailWorks) routes, scenarios, consists and assets on Linux and Windows.

## Features

- Browse routes and scenarios, with your completion, score and medals.
- Edit scenario consists: replace, swap or delete vehicles, and delete services.
- Save consist presets and replace track rules across a route.
- Find missing assets and search installed vehicles.
- Install `.rwp` and `.rpk` packages and convert between `.bin` and `.xml`.

Scenario and track edits are backed up first.

The [documentation](https://railworksforge.com/docs) covers first-run setup, each feature, backups, Wine on Linux and troubleshooting.

## Download

Windows and Linux builds are attached to each [GitHub release](https://github.com/JoelCrosby/Railworks-Forge/releases). Extract the archive and run `railworks-forge` (`RailworksForge.exe` on Windows).

You need a RailWorks installation with its `Assets` and `Content` folders. Saving XML back to BIN uses its `serz64.exe`, which runs through Wine on Linux.

## Building

The app uses .NET 11 and Avalonia.

```bash
dotnet run --project src/RailworksForge
```

To release, set `<Version>` in `Directory.Build.props` and push a matching `v` tag. The release workflow attaches the builds to a draft GitHub release.

On Arch Linux, `build/install.sh` builds and installs the `railworks-forge-git` package.

## Files

Settings and logs are in `~/.config/RailworksForge` and caches in `~/.cache/RailworksForge`, or under `XDG_CONFIG_HOME` and `XDG_CACHE_HOME` on Linux when set.

## Licence

Railworks Forge is released under the [MIT licence](LICENSE).
