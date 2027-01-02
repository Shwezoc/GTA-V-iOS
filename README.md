# GTA V iOS Port — Shwezoc

**Goal:** an unofficial, lightweight native iOS port of GTA V. This is a porting project, not a new GTA-inspired game and not a full desktop-game installation copied onto a phone.

The first milestone is a small playable slice that preserves GTA V's identity and selected original systems while loading only a limited area, selected characters/vehicles, and the required gameplay resources.

> The repository contains original integration code and build tooling. It does not publish Rockstar source code, proprietary game executables, generated game code, game shaders, or proprietary game archives. Use only game data you are legally entitled to use.

## Target and constraints

- Development device: iPhone 11 / A13 (experimental target; compatibility is not guaranteed).
- User-side development: iPhone only. No local Mac or Windows PC is assumed.
- Build infrastructure: GitHub Actions, including cloud macOS runners for iOS-native components.
- Preferred runtime direction: `andrewnakas/gtav-recomp` with ReXGlue + Plume/Xenos and MoltenVK.
- Important distinction: `gtav-recomp` is a static recompilation/runtime project; it is not Rockstar's original RAGE Engine source code.

## Lightweight port scope

We do **not** plan to load the entire Los Santos world, every interior, every mission, all ambient scripts, every vehicle/NPC, or GTA Online for the first playable build.

The first slice targets:
- a limited, streamed GTA V area;
- Franklin with a small set of movement animations;
- one BMW M5 F90;
- third-person camera and on-foot movement;
- vehicle entry/exit, basic driving and collision;
- a small active NPC population;
- mobile touch controls and local saves;
- mobile LOD, texture, memory and draw-distance budgets.

A smaller content footprint does not remove the need for compatible game code and runtime support for the original systems we retain. The game executable/build inputs needed by the static-recompilation pipeline are distinct from the map tiles, mission content and other assets that we can omit from the first slice.

See [LIGHTWEIGHT_PORT_SCOPE.md](docs/LIGHTWEIGHT_PORT_SCOPE.md) for the scope, verified asset inventory and engineering gates.

## Assets already processed

- **Franklin:** a ped resource was produced with `.ydd`, `.yft`, `.ymt` and `.ytd` files. The animation pipeline produced a skinned GLB with four clips (idle, walk, run, sprint), 106 matched bone IDs, and a retargeted native-format YCD intermediate. Playback in the actual game runtime still needs validation.
- **BMW M5 F90:** the GTA V YFT/YTD vehicle resources were converted to GLB. The high-detail conversion contains 274,642 triangles and 111 textures; it needs mobile LOD and texture optimization before A13 testing.

These are valuable game resources, but GLB is currently an interchange/test format, not proof that the upstream RAGE renderer can load them directly. The original RAGE resource path must be preserved for native integration.

The [iOS asset compatibility audit](.github/workflows/ios-asset-audit.yml) downloads the existing Franklin and BMW CI artifacts and validates their structure without committing the binary assets to the public repository. The [Franklin + BMW RPF7 packaging workflow](.github/workflows/package-bmw-dlc-rpf.yml) builds a combined native DLC archive in ephemeral CI, verifies it with CodeWalker, and retains only a metadata report.

## Native runtime status

The `RAGE iOS Runtime Shell (no game data)` workflow completed successfully for both `apple-a14` and experimental `apple-a13` in [run 47, attempt 6](https://github.com/Shwezoc/GTA-V-iOS/actions/runs/51564504687) on 2026-12-30. Both matrix jobs completed all 12 build/package steps, including the macOS ReXGlue host SDK, iOS ReXGlue runtime SDK, MoltenVK, upstream shell compilation, bundle checks, and artifact upload. The A13 artifact is [here](https://github.com/Shwezoc/GTA-V-iOS/actions/runs/51564504687/artifacts/18234922302); the A14 artifact is [here](https://github.com/Shwezoc/GTA-V-iOS/actions/runs/51564504687/artifacts/17907741129). Both are unsigned arm64 shells and intentionally omit the generated game library and game-derived shaders. The A13 result proves only that the host components compile for that CPU target; it is **not** proof that GTA V launches or runs on iPhone 11.

**Upstream release tracking (checked 2027-01-02):** the repository's `upstream/gtav-recomp` gitlink is pinned to `2a76184f563e4b604a88bea8eeed1334e77f3220`, while upstream tag `v0.6.2` resolves to `90ed840861adf263474dc0edd4c80d034cd12e68` (273 commits ahead). Upstream v0.6.2 documents building an iPhone IPA from its Windows, Linux, or macOS computer packages. This does **not** make this fork's current `tools/build_local_ios_game_dylib.sh` cross-platform: that helper explicitly requires Darwin and remains the only local game-library path documented here. The upstream change set is broad (273 commits, including renderer, loader, shader, and platform changes), so the submodule is deliberately **not** advanced without a separate compatibility review of this fork's patches and build workflow. See the [v0.6.2 release](https://github.com/andrewnakas/gtav-recomp/releases/tag/v0.6.2) and [upstream iPhone build instructions](https://github.com/andrewnakas/gtav-recomp#iphone).

The local game-library helper supports `IOS_CPU_TARGET=apple-a13` (experimental), `apple-a14` (default), or `apple-a15`. It requires macOS, a locally generated source directory from the user's own game data, an LLVM toolchain, and an extracted shell artifact. It explicitly refuses to process generated game sources or write game-specific outputs inside this repository, and it does not upload those outputs.

The shell alone does not include:
- the generated GTA V game library (`gtav_game.dylib`);
- game-derived shader data;
- the user's game data/resources;
- an Apple-signed, installable IPA.

The next gates are to run the local game-library and shader-generation workflow on a compatible macOS host using the user's own legally obtained game data, then sign and install the resulting app and validate the first frame on a physical supported device. The current repository does **not** provide a cloud game-library build path, and the documented local helper requires macOS; therefore the stated iPhone-only development constraint is currently a blocker for the next milestone. The selective first-slice resource loader and Franklin/BMW native DLC integration also remain unvalidated in the actual game runtime.

## Hardware warning

The upstream documented baseline is A14 or newer. iPhone 11 uses A13 and is below that baseline. The A13 host shell has compiled experimentally. We will optimize the first slice aggressively, but will not claim game compatibility until the full app has been signed, installed and tested on the actual device.

## Repository layout

- `ios/` — native iOS host/prototype code
- `engine/` — portable frame/input scaffolding
- `upstream/gtav-recomp/` — pinned upstream source submodule
- `browser/` — interface and asset-preview experiments; not the target runtime
- `docs/` — architecture, asset audit and integration status
- `tools/` — dependency preparation and asset/build-input audit tooling
- `.github/workflows/` — cloud build and asset-validation workflows

## Milestone reporting

We report these separately:
1. native host/runtime build;
2. game-library build;
3. game-data and native-resource loading;
4. first frame from the actual GTA V runtime;
5. playable on-foot slice;
6. playable vehicle slice;
7. tested device compatibility.

A browser prototype, static asset preview, unsigned shell or successful CI compile must never be described as a playable GTA V port.
