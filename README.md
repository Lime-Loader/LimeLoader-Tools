# LimeInteropBuilder

A cross-platform CLI tool that turns a dumped Unity IL2CPP game (`libil2cpp.so` +
`global-metadata.dat`) into a ready-to-build MelonLoader mod project.

Given a game's il2cpp binary and metadata, it:

1. Runs [Cpp2IL](https://github.com/SamboyCoding/Cpp2IL) to recover stub ("dummy")
   assemblies describing the game's types and members.
2. Runs [Il2CppInterop](https://github.com/LemonLoader/Il2CppInterop)'s generator to
   turn those stubs into interop assemblies your mod code can actually call against.
3. Scaffolds a `dotnet` project (`.csproj` + a starter `MelonMod` class) that
   references the generated interop assemblies and the MelonLoader runtime, ready
   to open and build.

Everything runs in-process against managed libraries pulled from the
[Lime-Loader/LimeLoader](https://github.com/Lime-Loader/LimeLoader) release bundle -
there's no bundled native/platform-specific binary, so the tool works the same way
on Windows, Linux, and macOS.

## Requirements

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Internet access on first use (to fetch the dependency bundle; it's cached after that)

## Using a published build

```
LimeInteropBuilder generate \
  --libil2cpp path/to/libil2cpp.so \
  --metadata path/to/global-metadata.dat \
  --unity-version 6000.2.13f1 \
  --output ./MyMod \
  --name MyMod
```

This produces `./MyMod/MyMod.csproj`, a starter `MyModMod.cs`, and the
`Dependencies/`/`Interop/` folders it references. `cd ./MyMod && dotnet build` should
succeed immediately.

Options:

| Flag | Required | Description |
|---|---|---|
| `--libil2cpp` | yes | Path to the game's `libil2cpp.so` |
| `--metadata` | yes | Path to the game's `global-metadata.dat` |
| `--unity-version` | yes | The game's Unity version (e.g. `6000.2.13f1`) |
| `--output` | yes | Directory to scaffold the project into |
| `--name` | no | Project/assembly name (default `GeneratedMod`) |
| `--melon-data-version` | no | LimeLoader release tag to source dependencies from (default `v-1.0.0`) |
| `--force-redownload` | no | Ignore the cached dependency bundle and fetch again |

The dependency bundle is cached per-version under your OS's local app data folder
(`~/.local/share/LimeInteropBuilder` on Linux, `%LOCALAPPDATA%\LimeInteropBuilder` on
Windows, `~/Library/Application Support/LimeInteropBuilder` on macOS), so only the
first run needs network access.

## Building from source

```
dotnet run --project src/LimeInteropBuilder dev-fetch-build-deps
dotnet build src/LimeInteropBuilder.Cpp2IlWorker
dotnet build src/LimeInteropBuilder.InteropWorker
dotnet build src/LimeInteropBuilder
```

`dotnet src/LimeInteropBuilder/bin/Debug/net8.0/LimeInteropBuilder.dll generate ...` is
then ready to use.

`dev-fetch-build-deps` downloads the same dependency bundle used at runtime into
`.deps/melon_data/` at the repo root, which `Cpp2IlWorker`/`InteropWorker` compile
against via `HintPath` references (they're not on NuGet - see below). This has to
happen before the first build of those two projects.

## Releasing for all desktop platforms

```
./build-release.sh
```

Builds self-contained, standalone distributables (no separate .NET install required to
run them) for `win-x64`, `linux-x64`, `osx-x64`, and `osx-arm64`, and zips each one to
`dist/LimeInteropBuilder-<rid>.zip`. Cross-compiling all four works from a single host
OS - the .NET SDK doesn't need a matching native toolchain for a managed, non-AOT
publish like this one, so a Linux dev machine can build the Windows and macOS versions
too. Pass specific RIDs to build a subset, e.g. `./build-release.sh linux-x64`.

## Architecture

```
src/
  LimeInteropBuilder/              the CLI you actually run
  LimeInteropBuilder.Cpp2IlWorker/     internal worker: runs Cpp2IL.Core
  LimeInteropBuilder.InteropWorker/    internal worker: runs Il2CppInterop.Generator
```

Two things worth explaining:

**Why the loose DLLs instead of NuGet?** `AsmResolver` and `Il2CppInterop.Generator`
have public NuGet packages, but LimeLoader ships its own patched builds of them, and
`MelonLoader.dll` itself was never published to NuGet at all. `DependencyCache`
(in the main project) downloads the exact bundle LimeLoader itself ships, so what
this tool generates matches what a real LimeLoader install expects at runtime.

**Why three projects instead of one?** Cpp2IL.Core and Il2CppInterop.Generator each
require a *different, incompatible* build of AsmResolver.DotNet (confirmed by
actually running both against the same input - loading both into one process throws
a `TypeLoadException`/`MissingMethodException` because they don't agree on
`AsmResolver.DotNet`'s public shape). A single process can only bind one assembly to
a given simple name at a time, so the two generation stages can't share a process's
default load context. `LimeInteropBuilder` stays free of both dependency sets and
runs each worker as a child process instead - still one tool, one command, one
`dotnet publish` output (the workers ship in a `workers/` subfolder next to it), just
with the stage isolation genuinely required to make both libraries work correctly.

## Notes

- The tool only touches Cpp2IL's `dummydll` output format and the parts of
  Il2CppInterop.Generator needed for interop assembly generation - neither path
  requires native disassembly (Iced/Disarm are pure managed), so no platform-specific
  native libraries are needed anywhere in this tool.
- `--unity-version` accepts anything `AssetRipper.Primitives.UnityVersion.Parse`
  understands, i.e. the same format Unity itself uses (`6000.2.13f1`, `2021.3.4f1`, ...).
