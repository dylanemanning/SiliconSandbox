#!/bin/bash
set -euo pipefail

# Build the Linux x86_64 plugin from the same engine sources as Windows and macOS.
# Used by the Linux Unity editor, so the Linux CI runner executes the native
# simulation tests instead of skipping them.
#
# Zig's toolchain (pip install ziglang) targets glibc 2.17 and links libc++
# statically, so the library loads on any Linux the Unity editor supports,
# including the older Ubuntu inside the CI test container. A plain g++ build on a
# new distro would require that distro's glibc and fail to load there.
script_dir="$(cd "$(dirname "$0")" && pwd)"
repo_dir="$(cd "$script_dir/../.." && pwd)"
plugin_dir="$repo_dir/Assets/Plugins/Linux/x86_64"
mkdir -p "$plugin_dir"

python3 -m ziglang c++ -target x86_64-linux-gnu.2.17 -std=c++17 -O2 -fPIC -shared -s \
  "$script_dir/src/plugin.cpp" "$script_dir/src/gates.cpp" \
  "$script_dir/src/netlist.cpp" "$script_dir/src/simulator.cpp" \
  -o "$plugin_dir/libSiliconPlugin.so"

# Every export LogicEngine.cs binds to must be present.
for symbol in Silicon_EvaluateGate Silicon_EvaluateCircuit Silicon_LoadCircuit Silicon_Tick Silicon_UnloadCircuit; do
  objdump -T "$plugin_dir/libSiliconPlugin.so" | grep -q " $symbol\$" || { echo "missing export $symbol" >&2; exit 1; }
done
echo "Built Linux SiliconPlugin: $plugin_dir/libSiliconPlugin.so"
