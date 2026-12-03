[![.NET Core Desktop](https://github.com/JoelCrosby/Railworks-Forge/actions/workflows/dotnet-desktop.yml/badge.svg)](https://github.com/JoelCrosby/Railworks-Forge/actions/workflows/dotnet-desktop.yml)

# Railworks Forge

A Windows app for managing Train Simulator (RailWorks) routes, scenarios, consists and assets.

## Features

- Browse routes and scenarios, with your completion, score and medals.
- Edit scenario consists: replace, swap or delete vehicles, and delete services.
- Save consist presets and replace track rules across a route.
- Find missing assets and search installed vehicles.
- Install `.rwp` and `.rpk` packages and convert between `.bin` and `.xml`.

Scenario and track edits are backed up first.

The [documentation](https://railworksforge.com/docs) covers first-run setup, each feature, backups and troubleshooting.

## Download

Builds are attached to each [GitHub release](https://github.com/JoelCrosby/Railworks-Forge/releases). On Windows, run the `-setup.exe` installer, or extract the `.zip` to use the app without installing it. Both update themselves from later releases. A Linux build is also available.

You need a RailWorks installation with its `Assets` and `Content` folders.

## Building

The app uses .NET 11 and Avalonia.

```bash
dotnet run --project src/RailworksForge
```

To release, set `<Version>` in `Directory.Build.props` and push a matching `v` tag. The release workflow attaches the builds to a draft GitHub release. Publishing the draft also offers the update to installed copies.

On Arch Linux, `build/install.sh` builds and installs the `railworks-forge-git` package.

## Files

Settings and logs are in `~/.config/RailworksForge` and caches in `~/.cache/RailworksForge`, or under `XDG_CONFIG_HOME` and `XDG_CACHE_HOME` on Linux when set.

## Licence

Railworks Forge is released under the [MIT licence](LICENSE).
