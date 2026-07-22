#!/usr/bin/env bash
# Builds self-contained LimeInteropBuilder distributables for all desktop platforms.
# Each platform's zip is fully standalone: no separate .NET install required to run it.
#
# Usage: ./build-release.sh [rid ...]
#   With no arguments, builds for win-x64, linux-x64, osx-x64, and osx-arm64.
#   Cross-compiling all of these works from any single host OS - the .NET SDK doesn't
#   need a matching native toolchain for managed, non-AOT publishes like this one.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

CONFIGURATION="Release"
DEPS_MARKER=".deps/melon_data/.complete"
DIST_DIR="dist"

RIDS=("$@")
if [ ${#RIDS[@]} -eq 0 ]; then
    RIDS=(win-x64 linux-x64 osx-x64 osx-arm64)
fi

echo "==> Ensuring build-time dependencies are present..."
if [ ! -f "$DEPS_MARKER" ]; then
    dotnet run --project src/LimeInteropBuilder -- dev-fetch-build-deps
else
    echo "    already fetched ($DEPS_MARKER exists)"
fi

rm -rf "$DIST_DIR"
mkdir -p "$DIST_DIR"

for RID in "${RIDS[@]}"; do
    echo
    echo "==> Building $RID..."
    OUT="$DIST_DIR/$RID"
    rm -rf "$OUT"

    dotnet publish src/LimeInteropBuilder.Cpp2IlWorker/LimeInteropBuilder.Cpp2IlWorker.csproj \
        -c "$CONFIGURATION" -r "$RID" --self-contained true \
        -o "$OUT/workers/Cpp2IlWorker"

    dotnet publish src/LimeInteropBuilder.InteropWorker/LimeInteropBuilder.InteropWorker.csproj \
        -c "$CONFIGURATION" -r "$RID" --self-contained true \
        -o "$OUT/workers/InteropWorker"

    dotnet publish src/LimeInteropBuilder/LimeInteropBuilder.csproj \
        -c "$CONFIGURATION" -r "$RID" --self-contained true \
        -p:SkipWorkerCopy=true \
        -o "$OUT"

    echo "==> Packaging $RID..."
    (cd "$DIST_DIR" && zip -rq "LimeInteropBuilder-$RID.zip" "$RID")
    rm -rf "$OUT"
done

echo
echo "==> Done. Archives:"
ls -la "$DIST_DIR"/*.zip
