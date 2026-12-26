#!/usr/bin/env bash
# Rebuild every vehicle blockout: meshes, summaries and previews into out/.
# Blender exits 0 even when a script fails, so this checks each log for "BUILD OK".
set -u
here="$(cd "$(dirname "$0")/.." && pwd)"
blender="${BLENDER_EXE:?set BLENDER_EXE to the Blender 3.6 blender.exe}"
logs="$(mktemp -d)"
fail=0
for script in "$here"/tools/blender/build_*.py; do
  name="$(basename "$script" .py)"
  "$blender" --background --factory-startup --python "$script" -- "$here/out" > "$logs/$name.log" 2>&1
  if grep -q "^BUILD OK" "$logs/$name.log"; then
    grep "^BUILD OK" "$logs/$name.log"
  else
    echo "FAILED $name (log: $logs/$name.log)"; grep -A5 Traceback "$logs/$name.log"; fail=1
  fi
done
exit $fail
