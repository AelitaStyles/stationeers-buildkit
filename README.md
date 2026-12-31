# Stationeers BuildKit

Shared build, static-analysis, version-generation, asset-conversion, and deployment infrastructure for Stationeers BepInEx / StationeersLaunchPad mods and `*kit` libraries.

## Contents

- `StationeersBuildKit.Analyzers.props` and `StationeersBuildKit.globalconfig`: Unified Roslyn `.NET` analyzers, `SonarAnalyzer.CSharp`, `CodeMetricsConfig.txt` (`CA1502: 15`, `CA1505: 20`, `CA1506: 30`), and global error severities imported by every mod and kit `Directory.Build.props`.
- `StationeersBuildKit.Mod.props`: Unified `net48` Stationeers mod target, Steam installation discovery, `Krafs.Publicizer` setup, game/LaunchPadBooster assembly references, and `GenerateVersion` target.
- `VersionGenerator/`: Single canonical build-time `VersionInfo.g.cs` generator driven by `git describe --tags --dirty --always`.
- `DocGenerator/`: Zero-dependency `.NET 10` static HTML documentation generator that parses source XML comments, `.props` options, and `README.md` into accessible GitHub Pages `docs/` sites (`dotnet run --project DocGenerator/DocGenerator.csproj -- --all ..`).
- `Assets/build_assets.py`: Embedded `.glb`, `.dds.gz`, and `.wav` asset pipeline.
- `Unity/dump_assets.py` and `Unity/build_blend.py`: Game asset extraction and Blender reconstruction utilities.
- `build.sh`: Canonical build, test, asset-conversion, and atomic mod deployment script (auto-copying any `Assets/Native/**/LICENSE*.txt` notices and supporting optional `build.hooks.sh`).

## Usage

In a mod or kit `Directory.Build.props`:

```xml
<Project>
	<PropertyGroup>
		<StationeersBuildKitDir Condition="'$(StationeersBuildKitDir)' == ''">$(MSBuildThisFileDirectory)../stationeers-buildkit</StationeersBuildKitDir>
	</PropertyGroup>
	<Import Project="$(StationeersBuildKitDir)/StationeersBuildKit.Analyzers.props" />
</Project>
```

In a mod `.csproj`:

```xml
<PropertyGroup>
	<StationeersBuildKitDir Condition="'$(StationeersBuildKitDir)' == ''">../stationeers-buildkit</StationeersBuildKitDir>
</PropertyGroup>
<Import Project="$(StationeersBuildKitDir)/StationeersBuildKit.Mod.props" />
```
