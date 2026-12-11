# SiliconPlugin

The native logic engine for Silicon Sandbox. C++ compiled to a shared library and called from
Unity through `Assets/Scripts/LogicEngine/LogicEngine.cs`.

## Layout

```
src/gates.h            Gate type and status enums, EvaluateGate declaration
src/gates.cpp          The evaluator. Plain C++ — no Unity, no DLL awareness
src/netlist.h          Netlist input structs, CircuitGraph, NetlistStatus, ParseNetlist declaration
src/netlist.cpp        The netlist parser (#9). Plain C++, same rules as gates.cpp
src/simulator.h        SimulateStatus, EvaluateCircuit and TickCircuit declarations
src/simulator.cpp      Zero-delay one-pass evaluator (#12) and unit-delay tick (#10). Plain C++
src/plugin.cpp         The extern "C" export surface. The only DLL-aware file
tests/truth_table.cpp  Gate evaluator verification. Builds and runs without Unity
tests/graph_parser.cpp Netlist parser verification. Builds and runs without Unity
tests/circuit_eval.cpp Silicon_EvaluateCircuit verification. Builds and runs without Unity
tests/tick.cpp         Silicon_LoadCircuit / Silicon_Tick verification (#10). Builds and runs without Unity
tests/PluginCheck/     Loads the committed library through LogicEngine.cs (.NET, Windows/macOS). Run in CI
```

The split is deliberate: `gates.cpp` stays portable and testable on its own, and everything that
crosses the managed/native boundary lives in `plugin.cpp`. Anything added to the exported surface
must stay C-compatible — `extern "C"`, plain types, no C++ classes or `std::` types across the
boundary, no exceptions allowed to escape.

## Building

Run these commands from this directory (`native/SiliconPlugin/`).

**Gate tests** — the full truth table for every gate (AND, OR, NOT, NAND, NOR, XOR, XNOR, BUFFER),
multi-input folds, TC-3.2.9 (NOT of a gate equals its inverted gate), and the error contract. Exits
non-zero on any failure.

```sh
g++ -Wall -Wextra -o truth_table.exe tests/truth_table.cpp src/gates.cpp
./truth_table.exe
```

**Parser tests** — graph construction for the sample netlists, unwired pins, every node type,
cycle detection, and every `NetlistStatus` error code. Exits non-zero on any failure.

```sh
g++ -Wall -Wextra -o graph_parser.exe tests/graph_parser.cpp src/netlist.cpp src/gates.cpp
./graph_parser.exe
```

**Circuit tests** — `Silicon_EvaluateCircuit` itself (parse + evaluate, the call Unity makes): every
gate between sources and an LED, a multi-level circuit listed out of order, fan-out, unwired pins,
the states-array contract, feedback loops, and error pass-through. Exits non-zero on any failure.

```sh
g++ -Wall -Wextra -o circuit_eval.exe tests/circuit_eval.cpp src/plugin.cpp src/netlist.cpp src/simulator.cpp src/gates.cpp
./circuit_eval.exe
```

**Tick tests** — the unit-delay simulation the game runs (#10): loaded-circuit lifetime and error
codes, the issue's 3-gate circuit against the zero-delay evaluator for every input, one tick of
delay per gate (none for sources and LEDs), unwired pins, an `A AND NOT A` glitch, inverter-ring
oscillators, a NOR SR latch (including the S = R = 1 release race) and a gated D latch. Exits
non-zero on any failure.

```sh
g++ -Wall -Wextra -o tick.exe tests/tick.cpp src/plugin.cpp src/netlist.cpp src/simulator.cpp src/gates.cpp
./tick.exe
```

**PluginCheck** loads the committed library for the host platform through the real
`LogicEngine.cs`, checks every gate truth table and the error contract, evaluates whole circuits, ticks them (ripple, SR latch, oscillator, tick errors),
and checks that debug sections were stripped. CI runs it on both Windows and macOS. Needs
.NET 8; run from the repository root:

```sh
dotnet run -c Release --project native/SiliconPlugin/tests/PluginCheck
```

With only a newer SDK/runtime installed locally, restore and run its target explicitly:

```sh
dotnet restore native/SiliconPlugin/tests/PluginCheck -p:TargetFramework=net10.0
dotnet run --no-restore -c Release --project native/SiliconPlugin/tests/PluginCheck -p:TargetFramework=net10.0
```
The Unity EditMode and PlayMode tests also execute the native engine on Windows, macOS and
Linux. The Linux library (`Assets/Plugins/Linux/x86_64/libSiliconPlugin.so`) exists so the Linux
Unity CI runner runs those tests instead of skipping them. Rebuild it with
`native/SiliconPlugin/build-linux.sh` after changing anything in `src/` (needs `pip install ziglang`;
zig targets glibc 2.17 so the library also loads in the CI container's older Ubuntu).

**The Windows plugin:**

```sh
g++ -shared -O2 -static -s -o SiliconPlugin.dll src/plugin.cpp src/gates.cpp src/netlist.cpp src/simulator.cpp
```

`-static` is required now that `netlist.cpp` uses the C++ standard library. Without it, a MinGW build
depends on `libstdc++-6.dll` and `libgcc_s_seh-1.dll`, which Unity cannot find, and the plugin fails
to load with a `DllNotFoundException` even though `SiliconPlugin.dll` is sitting right there. Check
with `objdump -p SiliconPlugin.dll | grep "DLL Name"` — only system DLLs (KERNEL32, msvcrt or
api-ms-win-crt-*) should be listed.

`-s` strips debug sections and symbols. The committed DLL is a binary in git with no LFS, so every
rebuild adds its full size to the repo history permanently. Unstripped, the static MinGW build is
~700 KB; stripped it is ~200–230 KB depending on the MinGW version. Check with `objdump -h SiliconPlugin.dll` — there should be no
`.debug_*` sections. If you forget, `strip --strip-unneeded SiliconPlugin.dll` fixes an existing
build without touching the code.

Check the exports with `objdump -p SiliconPlugin.dll | grep Silicon_` — there should be five:
`Silicon_EvaluateGate`, `Silicon_EvaluateCircuit`, `Silicon_LoadCircuit`, `Silicon_Tick` and
`Silicon_UnloadCircuit`.

Then copy `SiliconPlugin.dll` into `Assets/Plugins/x86_64/`. Build output left in this directory is
gitignored; the committed binary is the copy under `Assets/`.

### Requirements

A 64-bit toolchain. Check with `g++ -dumpmachine` — it must report `x86_64-...`. The Windows editor and player use the x86_64 DLL; a 32-bit build will not load.
macOS uses the separate universal library described below.

### Gotchas

- **Link statically.** See the `-static` note above — a missing runtime DLL looks exactly like a
  missing plugin.
- **Strip before committing.** See the `-s` note above.
- **Close the Unity editor before rebuilding.** Unity holds a lock on loaded native libraries, so
  copying over the DLL fails silently while it is open and you end up debugging stale code.
- The DLL's platform settings live in `Assets/Plugins/x86_64/SiliconPlugin.dll.meta`, which is
  committed. Editor must be enabled with `OS: Windows` — Play mode loads the *Editor* entry, not
  Standalone.

## macOS (Apple Silicon and Intel)

Windows and macOS are required development/runtime targets. Both use the same C++ sources and
C ABI; no alternate managed simulation is substituted on the Mac.

With Xcode Command Line Tools installed, close Unity and rebuild from the repository root:

```sh
bash native/SiliconPlugin/build-macos.sh
```

The script builds `arm64` and `x86_64` slices with a macOS 11 deployment target, strips local
symbols, applies an ad-hoc signature, verifies both architectures, and installs the result at
`Assets/Plugins/macOS/libSiliconPlugin.dylib`. Intermediate output stays in ignored `Builds/`.
Commit the dylib and its `.meta` together. The Windows DLL remains separate and unchanged by
this command. Rebuild both platform libraries when modifying the native engine.

The importer enables this universal library for the macOS Editor and macOS standalone only.
The Windows DLL importer remains Windows-only, so Unity never loads the wrong binary for an OS.
The library depends only on macOS system libraries; it requires no Homebrew runtime on a tester's Mac.

Verify the shipped Mac binary:

```sh
xcrun lipo -archs Assets/Plugins/macOS/libSiliconPlugin.dylib
codesign --verify --strict Assets/Plugins/macOS/libSiliconPlugin.dylib
otool -L Assets/Plugins/macOS/libSiliconPlugin.dylib
dotnet run -c Release --project native/SiliconPlugin/tests/PluginCheck
```

Run Unity EditMode and PlayMode tests on a supported desktop before publishing changes. On a
Mac these include source-to-wire-to-LED propagation, separated wires, and geometric contact edits.
A missing native library on a supported platform is an error, not a passing skipped simulation.
macOS native checks are also part of BuildSystem alongside the existing Windows checks. Full
Windows player validation remains in the Windows build job; validate the macOS player locally.

## Simulation model (#10)

The game runs a **unit-delay** simulation: `Silicon_LoadCircuit` parses the circuit once when its
structure changes, and `Silicon_Tick` advances it one tick at a fixed rate. Every gate has exactly
one tick of propagation delay (its output at tick t+1 comes from its inputs at tick t); sources,
LEDs and wires have none. This is the same model as a Verilog/SystemVerilog gate-level simulation
with `#1` on every gate, and the same as Minecraft redstone. It means the game shows real timing:
signals ripple one gate per tick, unequal paths glitch, rings of inverters oscillate, latches hold
state, and a clock faster than the circuit's longest path breaks it.

The signal values live in the caller's `states` array, not in the DLL; the DLL keeps only the parsed
graph. `Silicon_Tick` returns how many nodes changed, and 0 means the circuit has settled.

Known limitation of equal delays: identical gates racing each other stay in lock-step instead of
one winning (an SR latch released from S = R = 1 oscillates; a ring of inverters started all-low
oscillates in phase). A Verilog simulation shows X in the same places. Real hardware breaks the tie
with noise.

## Adding to the exported surface

Every new export must also be added to the `-exported_symbol` list in `build-macos.sh`, or the
macOS library will not export it.

`LogicEngine.cs` holds mirrored copies of `GateType` and `GateStatus` (`gates.h`), `NetlistStatus`,
`NetlistNode` and `NetlistConnection` (`netlist.h`), and `SimulationStatus` (`simulator.h`). Nothing
verifies the correspondence at compile time, so change both sides in the same commit. Gate type values
are written into saved netlists, which makes them part of the on-disk format: append new types,
never renumber existing ones.
