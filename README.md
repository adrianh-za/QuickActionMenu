# Quick Action Menu

[![Build](https://github.com/adrianh-za/QuickActionMenu/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/adrianh-za/QuickActionMenu/actions/workflows/build.yml)
[![Test](https://github.com/adrianh-za/QuickActionMenu/actions/workflows/test.yml/badge.svg?branch=main)](https://github.com/adrianh-za/QuickActionMenu/actions/workflows/test.yml)
[![Release](https://github.com/adrianh-za/QuickActionMenu/actions/workflows/release.yml/badge.svg)](https://github.com/adrianh-za/QuickActionMenu/actions/workflows/release.yml)
[![Latest release](https://img.shields.io/github/v/release/adrianh-za/QuickActionMenu?include_prereleases&sort=semver)](https://github.com/adrianh-za/QuickActionMenu/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A lightweight Windows 11 utility that opens a customisable floating grid of your apps, files, folders,
websites and scripts from any global keyboard or mouse shortcut.

Built with .NET 10 and WinUI 3.

<img width="743" height="456" alt="image" src="https://github.com/user-attachments/assets/b87e1a96-0a9b-4f25-a6e9-8471fe8c9420" />

## Prerequisites

- Windows 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

## Build and run

```powershell
dotnet build QuickActionMenu.slnx
dotnet test --solution QuickActionMenu.slnx
dotnet run --project src/QuickActionMenu.App
```

## Releasing

Push a version tag (e.g. `git tag v0.1.0 && git push origin v0.1.0`). The Release workflow tests, publishes a
self-contained win-x64 build and attaches the zip and its checksum file to a GitHub release.

## Documentation

- [Specification](docs/Specification.md)
- [Architecture](docs/Architecture.md)
- [Implementation plan](docs/ImplementationPlan.md)
- [Contributor and agent guidelines](AGENTS.md)

## License

[MIT](LICENSE)
