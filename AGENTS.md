# Stationeers BuildKit

Shared sibling build and static-analysis kit imported by all Stationeers mods and `*kit` repositories.

## Key Invariants
- `StationeersBuildKit.globalconfig` (`is_global = true`) carries the workspace complexity and smell error rules (`CA1502`, `CA1505`, `CA1506`, `S3776`, `S1144`, `S1481`, `S2583`, `S9422 = none`) via `<GlobalAnalyzerConfigFiles>` so Roslyn enforces them reliably across sibling repositories and standalone CI checkouts.
- `GenerateVersion` runs with `DependsOnTargets="ResolveProjectReferences" BeforeTargets="CoreCompile"` and `WorkingDirectory="$(MSBuildProjectDirectory)"`, invoking the already-built `VersionGenerator.dll` directly so `git describe` queries the consuming mod repo with zero NuGet or shared `obj/` contention.
- `DocGenerator/` generates static accessible HTML reference docs (`docs/index.html`, per-module `<module>.html`, `style.css`, `search.js`, `search-index.js`, `.nojekyll`) from `README.md`, `*.props`, and `src/**/*.cs` XML doc comments; run `dotnet run --project stationeers-buildkit/DocGenerator/DocGenerator.csproj -- --all .` to regenerate all kit sites.
- `build.sh` replaces deployed DLLs atomically (`.tmp` + `mv -f`), removes stale loose `Assets/`, copies any `Assets/Native/**/LICENSE*.txt` notices, and sources an optional mod-local `build.hooks.sh`.
