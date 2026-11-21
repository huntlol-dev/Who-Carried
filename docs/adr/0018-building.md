# 18. Building and deploying

- Status: Accepted
- Date: 2026-11-21

## Context

The mod references the game's own DLLs, and every machine has the game somewhere else.

## Decision

Machine paths live in the untracked local.props (copy local.props.example). The version lives in WhoCarried.json, the manifest the game reads. The build stops early with a clear message when it can't find the game.

## Consequences

See the README's Building from source.

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`<PropertyGroup>`** (`local.props.example`)

  Copy to local.props (untracked) and fill in this machine's paths.

- **`<GameDir></GameDir>`** (`local.props.example`)

  Your Slay the Spire 2 folder: in Steam, right-click the game > Manage > Browse local files.

- **`<DotnetPath></DotnetPath>`** (`local.props.example`)

  Optional, for tools\deploy.ps1: a dotnet.exe with the .NET 9 SDK, if the one on PATH isn't.

- **`<Import Project="..\..\local.props" Condition="Exists('..\..\local.props')" />`** (`src/WhoCarried/WhoCarried.csproj`)

  Machine-specific settings (e.g. GameDir) live in the untracked local.props at the repo root.

- **`<GameData Condition="'$(GameData)' == ''">$(GameDir)\data_sts2_windows_x86_64</GameData>`** (`src/WhoCarried/WhoCarried.csproj`)

  Pass -p:GameData=<folder of the game's DLLs> to build against another game version's files.

- **`<Version>$([System.Text.RegularExpressions.Regex]::Replace($([System.IO.File]::ReadAllText('$(MSBuildThisFi...`** (`src/WhoCarried/WhoCarried.csproj`)

  The version lives in WhoCarried.json, the manifest the game reads; the assembly (and the mod's log) take it from there.

- **`<Target Name="CheckGameDir" BeforeTargets="ResolveAssemblyReferences" Condition="!Exists('$(GameData)\sts2....`** (`src/WhoCarried/WhoCarried.csproj`)

  The game's DLLs are referenced in place, so the build has to know where the game is installed.

- **`[string]$GameDir = '',`** (`tools/deploy.ps1`)

  Both default to the untracked local.props (see local.props.example).

- **`[string]$Dotnet = '',`** (`tools/deploy.ps1`)

  A dotnet with the .NET 9 SDK; falls back to the one on PATH.

