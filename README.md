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
