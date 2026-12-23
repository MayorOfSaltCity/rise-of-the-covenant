# rise-of-the-covenant

## World and population

Open the project with Unity 6000.0.85f2. The world scene is
`Assets/Scenes/GameWorld.unity`. The project-owned assets and their Unity
`.meta` files are versioned; locally imported third-party assets are not.

For a fresh checkout, import UMA 2.14f6 and the licensed Fantasy Garment for
UMA package into `Assets/UMA` and `Assets/FantasyGarment` respectively before
opening the world scene. The population scripts require UMA to compile. Then
run **Covenant > World > Populate** to rebuild the population and register
the garment assets with UMA. The population is generated in Play mode near
the main camera. Synty Sidekick and Standard Assets are also local imports and
are not required by the population generator.

## Lived-in environment

Open GameWorld and run **Covenant > World > Apply Surface Weathering** to
update its existing generated material assets and paving texture in place.
It does not rebuild the terrain, roads, buildings or population. This is
also applied by future world assembly automatically. Review/commit the
resulting generated asset changes if you want them in source control.

In Play mode, WorldLivedIn installs itself on the existing Trivium World.
Existing building albedo/normal textures are retained beneath world-space
grime, runoff, damp moss and vegetated climbing strands. Ground wear uses
one camera-local, terrain-conforming, deterministically seeded mesh without
colliders; settled leaves and stone chips use bounded mesh particle pools.

- Low: persistent grime and ground patches; sparse settled litter.
- Balanced: more settled litter and limited windblown leaves.
- High: denser litter and leaves, fine wind-driven sand and suspended dust.

The Unity quality setting caps the existing MobilePerformance adaptive tier
if a monitor is present. Rain/snow stop airborne sand and dust; wet surfaces
dry gradually. Precipitation and wind come from ClimateDirector when present.
The ashlands, river corridor and coastal terrain have different wear/debris
mixes. Moving debris is cosmetic, not collision or gameplay loot. The
weathering shader depicts rooted creeping plants on surfaces. A bounded,
terrain-local mesh adds real raised leaf cards to selected wall faces in Play
mode, independent of particle quality. It does not simulate plant growth.

Test in Unity 6000.0.85f2 using Edit Mode tests in Covenant.Weathering.Tests.
In Play Mode inspect Hearthspire, a river settlement and a harbour on Low,
Medium and High quality. Confirm that the world stays weathered at Low,
airborne sand/dust appear only at High in dry wind, and rain suppresses them.
Profile CPU, GPU and overdraw on actual target mobile devices before release.

## Vertical slice: Hearthspire physical materials and living population

The current quality pass preserves the authored settlements and UMA characters.
On opening GameWorld in Play Mode, the population streamer builds a bounded
near-camera NavMesh asynchronously from the existing terrain/building colliders.
Only reachable paths are accepted; no teleporting through buildings. Existing
NpcRoutine, NpcAutonomy, CharacterActions and CharacterMotion now drive the
streamed inhabitants. The playable protagonist (CH001) is left alone. The
population generator records occupation and landmark metadata when repopulated;
old scenes use known story-cast metadata and settlement-based background
fallbacks. Do not repopulate solely to try this pass.

The UMA locomotion controller must supply idle and walk clips; the driver selects
actual clips from the controller, disables root motion and blends according to
motor velocity. Role-specific task clips are used when present; otherwise NPCs
use idle poses and small purposeful destination changes. Artist-authored
occupation performances (including tool props, conversations and foot IK) still
need dedicated clips/content. This is not a replacement for quest/combat brains.

The Built-in pipeline now uses Linear colour space and runtime WorldLighting;
the active climate supplies weather and time of day if present. Standalone
review uses daylight, warm key/cooler ambient fill, fog, and a bounded pool of
lights at emissive forge/lamp geometry. Medium and High retain directional
shadows; the light pool is capped by actual quality and adaptive performance.
No URP migration, light probe bake or screen-space AO has been performed.

Run **Covenant > World > Apply Surface Weathering** to bake 1024-square albedo,
normal and linear packed roughness/AO/height maps for 18 existing architecture
materials and higher-resolution paving while retaining texture/material GUIDs.
The textures are upgraded deterministic synthetic maps, not photographic PBR
scans. Existing scene materials also get immediate shader-side relief, cavity
and weather response before this bake. The bake creates exact named `*_pbr.png`
assets and metas; the verification script fingerprints and allowlists these.
The scene itself is neither regenerated nor saved.

The acceptance target is a walking review of Hearthspire at Medium and High:
NPCs take actual routes, animate and pause at plausible destinations; sunlight
sculpts the architecture; materials retain believable detail at street distance.
Test on target devices and supply real art-directed textures and occupation
animations before considering the slice production-ready.

## Local verification and publishing (PowerShell)

Close Unity, including any instance that has this checkout open. Restore the
local licensed UMA and Fantasy Garment packages, have the .NET SDK installed,
and select the `feature/lived-in-world` branch. Run from the repository root:

```powershell
git fetch origin
git switch feature/lived-in-world
git pull --ff-only origin feature/lived-in-world
.\scripts\Verify-LivedInWorld.ps1
```

If the Hub installation is elsewhere, pass `-UnityPath 'C:\path\to\Unity.exe'`.
The script uses the exact editor version in ProjectSettings, validates shaders
with graphics enabled, bakes physical architecture maps and paving without altering the scene,
runs all six core specification projects and all Unity Edit Mode tests, and
requires the real GameWorld weathering and population/lighting Play Mode smoke tests to pass. Logs and NUnit XML
remain under ignored `Logs/LivedInVerification/<timestamp>/`.

After the automated gate passes, Unity opens GameWorld for visual inspection.
Close it after reviewing the weathering at Low and High quality and type
`PASS` only if it looks correct and the Console has no new errors. The script
checks that the reviewed assets still match the tested files, stages only the
explicitly listed generated weathering materials and paving textures, commits
them if changed, and pushes to `origin/feature/lived-in-world` without forcing.
Any source edits must already be committed on that branch before verification;
other uncommitted changes stop publishing. Previously modified allowlisted
baked assets can be reverified after a failed run.

Use `-VerifyOnly` to run automated checks without opening the interactive
review, committing, or pushing. It still bakes the paving, leaving any generated
changes in the working tree. On failure the script preserves existing work
and logs. The local checks do not replace profiling on target mobile hardware.


## Finalise the merged population and government (PowerShell)

On the desired branch containing the animation, occupation, soldiery and government changes,
close Unity and retain your existing local UMA and Fantasy Garment imports. Run:

```powershell
.\scripts\Finalize-WorldPopulation.ps1
```

The script reads the required Unity version (currently 6000.0.85f2), backs up the
existing GameWorld scene under ignored `Logs/WorldPopulationFinalization/`, runs the
six core specifications, adds **only the missing** personnel to the three inhabited
controlled settlements, verifies actual authored character identities, animation library,
2:1 ratios and government office landmarks, and runs Unity Edit Mode plus the real
world Play Mode smoke tests. Use `-UnityPath` for a different install location and
`-VerifyOnly` after the scene is already expanded. Logs and NUnit XML stay local.
The expected baseline is 311 bodies including Iren after adding 91 personnel to the
original 220-body scene; the actual additive calculation uses the existing residents.
Use a new game/save for the expanded roster. Open GameWorld to review movement,
guard posts, character appearances and Console before publishing the scene.
The script never rebuilds the terrain, runs the old scene assembler, commits or pushes.
Do not run the branch-specific lived-in publishing script on main. Review and commit
only the intended generated scene changes after visual acceptance.
