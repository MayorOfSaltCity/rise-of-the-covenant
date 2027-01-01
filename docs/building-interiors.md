# Building interiors and NPC usage

## Existing GameWorld

1. Open the existing project and run **Covenant > World > Upgrade Building Interiors**. This updates the generated residential/stall/warehouse prefab and mesh assets in place (not the terrain or the population scene identities), adds separate furniture assets, and creates the Inn prefab if absent. The command backs up the original affected files in `Logs/BuildingInteriorUpgrade`.
2. Run **Covenant > World > Refit Settlements to Landscape** to fit widened open doors and thresholds to the final surface and place inns near existing markets where an unobstructed, dry, road-accessible plot is found. Settlements without a safe plot retain their existing market-stall public-house service. Existing building positions and yaw remain unchanged. The existing 6 x 4 regional grid preflight still applies.
3. Save the updated generated assets and scene. New-world assembly uses the same designs and safe inn placement as part of its normal pipeline.

The prefab upgrade is explicit: pulling these source commits alone does not replace the previously generated binary prefab and mesh assets. No new scene is required.

## Reusable architecture

- Ember, River, Port, Free and Manor houses have hollow ground-floor walls, open door frames, walkable existing plinth/floor, geometric beds, a table, hearth and chest. Exterior dimensions, deterministic variants and existing mesh/prefab GUIDs are retained.
- Inns contain ground-floor beds, tables, a counter, barrels and a cooking hearth. The inn is a dedicated public-house building with no assumed animations.
- Warehouses have an open entrance, crates and a clear central aisle; market and forge stalls have worker/customer points on the terrain.
- Furnishings use the existing materials and separate real collision meshes. They are excluded from structural foundation detection through their separate asset location.
- BuildingInterior stores local-space standing/interaction points. PopulationNavigation resolves these to the intended floor, rather than treating the roof as the floor.

## NPC behaviour

- PopulationHousing assigns at most one resident per available bed, local to their settlement. Explicit story homes take priority; story-protected NPCs whose named home does not match an available residence retain their authored anchors. Ordinary residents without a free bed fall back to their previous home anchors. Existing allocations are retained across job changes, released on relocation/death, and captured in the population save. Loading older saves allocates available beds.
- Sleep/return-home activates the existing CharacterActions rest system only on arrival at a reachable bedside point. Nearby home tables may be used for existing food/water consumption; urgent or inaccessible meals do not require a return home. There is no invented lying-down, cooking or sitting animation.
- Workers use their assigned workplace points. Industry requires actual arrival at these points before production; shop purchases use customer points and existing stock/gold transactions. Inns host the existing mead and food recipes at separate brewing and cooking points, and evening visitors use customer points and the existing paid mead ledger.
- Presented citizens follow complete NavMesh paths. Abstract residents retain the existing logical travel model and update to the intended indoor elevation on arrival. Their saved/streamed indoor position is retained.
- Existing inventory, pay, resource and nutrition systems remain authoritative. Chest/barrel geometry does not create additional stock.

## Scope limits

Only ground floors are furnished and accessible for now. Doorways are open; no moving doors, procedural upper-floor stairs, physical chest inventory, guest-room booking, ownership UI, or seating/bed animations are included. Story-protected characters retain authored homes when matching residences are unavailable. Existing runtime construction modules are not converted into interior prefabs. Safe inns can be skipped in cramped sites, which retain market service. The existing capacity and local-navigation limitations still apply; not every population member is guaranteed an available bed or reachable indoor point.
