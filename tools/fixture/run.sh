#!/bin/sh
# Headless checks on a copy of a save: mod-check with the framework and the mod, then the same with the data phase run and the
# scripted fixture mod (tools/runner). Reads the game folders only; the save and the framework are copied into the work folder.
#
#   tools/fixture/run.sh <empty work folder> <save folder>...
#
# VF_DIR: the framework to run against (default: the one built by tools/build-vf.sh). MEITOU_GAME_DIR (required): the Meitou version folder.
set -eu

H=$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)
command -v cygpath >/dev/null && H=$(cygpath -m "$H")
WORK=${1:?usage: run.sh <work folder> <save folder>...}
shift
[ $# -gt 0 ] || { echo "usage: run.sh <work folder> <save folder>..." >&2; exit 2; }
GAME=${MEITOU_GAME_DIR:?set MEITOU_GAME_DIR to the Meitou version folder}
export MeitouGameDir="$GAME"
VF_DIR=${VF_DIR:-$H/upstream-build/VehicleFramework}

dotnet build "$H/MeitouVehicles.csproj" -c Release --nologo -v q
dotnet build "$H/tools/fixture/VehiclesFixture.csproj" -c Release --nologo -v q
dotnet build "$H/tools/runner/DataCheck.csproj" -c Release --nologo -v q

mkdir -p "$WORK"
command -v cygpath >/dev/null && WORK=$(cygpath -m "$WORK")
# The engine takes a mod's name from its folder.
rm -rf "${WORK:?}/VehicleFramework"
cp -r "$VF_DIR" "$WORK/VehicleFramework"
failed=0
for save in "$@"; do
    name=$(basename "$save")
    rm -rf "${WORK:?}/$name"
    cp -r "$save" "$WORK/$name"
    # 1. The released tool, as is. It runs no data phase, so it proves loading and determinism, not the records.
    "$GAME/meitou-tools.exe" mod-check "$WORK/$name" --ticks 2000 --mod "$WORK/VehicleFramework" \
        --mod "$H/out/MeitouVehicles" >"$WORK/$name-base.log" 2>&1 && echo "exit 0" >>"$WORK/$name-base.log" || echo "exit $?" >>"$WORK/$name-base.log"
    # 2. The same comparison with the data phase run first, and the scripted fixture mod.
    dotnet "$H/tools/runner/out/DataCheck.dll" "$WORK/$name" "${FIXTURE_TICKS:-7000}" "$WORK/VehicleFramework" "$H/out/MeitouVehicles" \
        "$H/tools/fixture/out" >"$WORK/$name-fixture.log" 2>&1 && echo "exit 0" >>"$WORK/$name-fixture.log" || echo "exit $?" >>"$WORK/$name-fixture.log"
    # 3. The scripted world saved, then that save loaded again: with the mod, and with it removed (the framework alone).
    MV_SAVE_OUT="$WORK/$name-saved" dotnet "$H/tools/runner/out/DataCheck.dll" "$WORK/$name" "${FIXTURE_TICKS:-7000}" \
        "$WORK/VehicleFramework" "$H/out/MeitouVehicles" "$H/tools/fixture/out" >"$WORK/$name-save.log" 2>&1 \
        && echo "exit 0" >>"$WORK/$name-save.log" || echo "exit $?" >>"$WORK/$name-save.log"
    dotnet "$H/tools/runner/out/DataCheck.dll" "$WORK/$name-saved" 600 "$WORK/VehicleFramework" "$H/out/MeitouVehicles" \
        >"$WORK/$name-reload.log" 2>&1 && echo "exit 0" >>"$WORK/$name-reload.log" || echo "exit $?" >>"$WORK/$name-reload.log"
    dotnet "$H/tools/runner/out/DataCheck.dll" "$WORK/$name-saved" 600 "$WORK/VehicleFramework" \
        >"$WORK/$name-removed.log" 2>&1 && echo "exit 0" >>"$WORK/$name-removed.log" || echo "exit $?" >>"$WORK/$name-removed.log"
    for run in base fixture save reload removed; do
        echo "== $name ($run): $WORK/$name-$run.log"
        grep -E 'loaded from|data phase|meitou-vehicles|mv-fixture|VehicleFramework:|PASS|FAIL|^ok|rror|xception|^exit' "$WORK/$name-$run.log" | sort | uniq -c
    done
    # A script that stops, or runs out of ticks, fails no check by itself: each must say it got to its end.
    for run in fixture save; do
        for end in mv-fixture mv-acquisition; do
            grep -q "$end done" "$WORK/$name-$run.log" || { echo "FAILED: $name ($run) never printed '$end done'"; failed=1; }
        done
    done
    for run in base fixture save reload removed; do
        grep -qx 'exit 0' "$WORK/$name-$run.log" || { echo "FAILED: $name ($run) did not exit 0"; failed=1; }
        grep -q 'mv-fixture: FAIL' "$WORK/$name-$run.log" && { echo "FAILED: $name ($run) has failed checks"; failed=1; }
    done
done
exit $failed
