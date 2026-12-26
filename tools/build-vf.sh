#!/bin/sh
# Builds Meitou Vehicle Framework (AGPL-3.0, unmodified) from a local clone into upstream-build/, as a compile and test reference.
# The clone is only read (git archive). Nothing is installed.
#
#   tools/build-vf.sh                 the clone beside this repo, in Meitou-Harness/upstream
#   VF_CLONE=<path> tools/build-vf.sh
set -eu

ROOT=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
# MSBuild needs a drive path under Git Bash.
command -v cygpath >/dev/null && ROOT=$(cygpath -m "$ROOT")

VF_CLONE=${VF_CLONE:-$ROOT/../Meitou-Harness/upstream/VehicleFramework}
VF_COMMIT=${VF_COMMIT:-v0.5.1}
REF=${MEITOU_REF_DIR:-${USERPROFILE:-$HOME}/.nuget/packages/meitou.references/0.50.0/assemblies/net11.0/ref}
OUT="$ROOT/upstream-build"
SRC="$OUT/src"

rm -rf "$SRC" "${OUT:?}/VehicleFramework"
mkdir -p "$SRC" "$OUT/VehicleFramework"
git -C "$VF_CLONE" archive "$VF_COMMIT" | tar -x -C "$SRC"
version=$(sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' "$SRC/mod/meitou.json" | head -n 1)
# From the source folder, where global.json selects the SDK.
(cd "$SRC" && dotnet build src/VehicleFramework/VehicleFramework.csproj -c Release --nologo -v q -p:MeitouGameDir="$REF" -p:Version="$version")
cp -r "$SRC/mod/." "$OUT/VehicleFramework/"
cp "$SRC/src/VehicleFramework/bin/Release/net11.0/VehicleFramework.dll" "$SRC/LICENSE" "$OUT/VehicleFramework/"
echo "built VehicleFramework $version from $VF_COMMIT"
