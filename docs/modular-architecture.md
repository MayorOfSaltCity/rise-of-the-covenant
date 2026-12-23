# Medieval architecture: design from the kit

The medieval creation scene is a catalogue of source-prefab instances. Its **327 structural and furnishing references** were indexed by exact Unity GUID in `Design/architecture/medieval-kit-index.json` (80 core building parts, 18 interior wall parts, 30 exterior building sections, 30 façades, 44 village-wall pieces, 32 ramparts and additional doors, stairs, battlements and stalls). This index is evidence of referenced parts, not measured geometry. The imported scene's local transform overrides do not establish module dimensions or snap points.

The referenced structural prefab assets are not present in the currently synced Magic Pig Games asset tree. Restore the complete vendor pack locally via the existing Unity Asset Store entitlement. Do not reconstruct vendor geometry, invent GUIDs, or copy the demo settlement.

## Workbench

In Unity, choose **Covenant > Architecture > Survey Medieval Kit**. This resolves the actual imported assets via GUID, measures native-scale mesh bounds and pivots, counts meshes/colliders, records source paths, material shaders and named connector transforms, and writes:

- `Logs/Architecture/kit-measurements.json`
- An exact missing/incompatible source report.

Choose **Build Native-Scale Kit Atlas** to get an isolated scene containing the measured real pieces grouped by their vendor families, without rescaling the bricks.

Choose **Build Measured Architectural Studies** to assemble isolated studies in `Assets/World/ArchitecturalStudies`. The algorithm selects matching measured wall and arch bays and lets actual roof spans determine the plan. It rejects combinations that require stretching modules or have incompatible dimensions. The first studies are an open Hearthspire forge workshop, a covered Confluence market arcade, and a Free Hearth communal hall. The hall additionally requires a matching floor layout. An unmatched study is reported, not fabricated. Every placed module is checked against the measured bounds and native scale. The studio is not in Build Settings and does **not** edit GameWorld.

The measurements and placement checks establish geometric fit, not wall-face orientation, join profile, load-bearing correctness, internal collision, roof watertightness, doors, navigation or visual quality. Review the actual studio in Unity, verify these properties, and only then author the final production recipe at a corresponding existing building footprint. No prefab catalogue may be presumed complete merely because its scene references exist.

## Architectural language (existing canon)

| Civilisation | Established design language | Relevant verified module families to investigate |
|---|---|---|
| C01 Ember hearth-clans | Basalt, dark timber, slate, forge fire | wall/arch bays, roof sections, wood, hearth/forge details |
| C02 River covenant | Stilted halls, whitewash, thatch, green tile | arches, supports, floor sections, façades, waterwheel |
| C03 Strait confederacy | Sandstone, whitewash, terracotta, harbours | warehouse-scale wall sections, balconies, stairs, village walls |
| C04 Highland dominion | Marble, red brick, blue slate, gilt | ramparts, tower sections, battlements, arched openings |
| C05 Free hearth communities | Reused imperial stone, ochre, thatch | repeated wall/floor sections, arcades, shared halls |
| C06 First empire ruins | Broken marble and serpent iconography | extant ruined fragments; no intact-house substitution |

The colour/material character must be preserved by appropriate compatible vendor materials or deliberate material variants, not by assuming the default pack colours suit every civilisation. Existing settlement coordinates, named landmarks, population anchors and roads are authoritative. Production integration should replace building visual/physical shells one at a time without moving them, then verify collisions and NPC routes.

## Batch review (Windows)

Close Unity. Run `.\\scripts\\Build-ArchitectureStudies.ps1` to run the measured studio and preserve the reports locally. Use `-SurveyOnly` for just the inventory, or `-Atlas` for the visual kit atlas. No automatic commit, push, world assembly or scene replacement occurs.
