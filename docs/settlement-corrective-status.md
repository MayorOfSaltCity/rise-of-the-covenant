# Corrective settlement work: incomplete

Continue using feature/settlement-local-contours. No visual or runtime acceptance is asserted by these source commits.

## Static findings

The rejected pass changed terrain after foundation and staircase generation. CovenantWorldAssembly.Ground continued reading the coarse 2 m array. Entrance approaches assumed transform.position.y + 0.05 and bounds.max.z, although WorldArchitecture.Door places thresholds at explicit offsets, including 0.3 m for EmberHouse and 1.7 m for RiverHouse. EmberHouse0.asset confirms a timber door panel centred at x=-1.6, y=1.45, z=4.55; its pivot is not the door.

Road paint was sampled at 2 m per alpha cell, and its distance query included a noise displacement up to 1 m. That displacement is larger than the half width of some paths. The existing dirt TerrainLayer does have albedo and normal texture references and 1.5 m tiling. The terrain material is serialized with a built-in terrain shader binding. These references alone do not establish visible road rendering in GameWorld.

GateArch has two authored lower support bases and an open centre. HasFoundation previously excluded gates and walls. A whole-bounds foundation would also obstruct that opening. Actual lower mesh faces are now used for support extensions.

Regional TerrainData is stored as binary Unity assets. The GitHub text reader cannot inspect its live heightmaps, alphamaps or object bindings. Those facts must be collected by local Editor diagnostics.

## Changes made

Refit and new-world assembly now bind Ground to the actual finished terrain before final building height resolution, foundation supports, crop geometry, entrance flights and road paint. The authored raised doorway offsets are retained rather than subtracting them from building height. Horizontal positions and yaw are retained by the corrective refit; broad regional elevations come from stored regional baselines when present, avoiding repeated local-edit accumulation.

The local terrain profile now includes bounded camber, up to 18 cm of cross-slope grading and 16 cm side-drain depression. These are height samples. The profile remains a limited first implementation, not a complete terrace/drainage engineering solution.

Fine terrain receives 1024 alpha cells per 512 m tile. Slope and elevation sampling use the active alphamap resolution and final TerrainData. Road paint no longer moves sideways with noise and has a 45 cm edge transition. Material keys are persisted with road segments. Existing material assets are reused.

CovenantStructureGeometry reads transformed authored vertices and identifies authored ashlar doorstep top quads by their generated dimensions. This removes transform-origin and roof-bound assumptions for those doors. It does not constitute a complete semantic entrance database: open-front workplaces and nonstandard doors can remain unresolved, and the heuristic needs local geometry review.

Support extension uses actual lower solid mesh faces instead of a slab across the entire bounds. Stair generation reserves and checks both endpoint landings, uses the measured threshold elevation, and emits vertical risers at the correct tread edge. Full geometric validation of landing support, contact and traversability is still outstanding.

All fine rebuild menu commands now invoke the full refit to invalidate dependent geometry.

## Local commands and evidence

Use Covenant > World > Refit Settlements to Landscape for the corrective existing-world pass. Generate Settlement Terrain (0.25 m) selects the finer resolution and invokes that dependency pass. Check Settlement Terrain Data checks terrain resolution, shared data, collider identity, grading budget and tile seams. Export Settlement Elevation Contours writes height-derived previews.

These commands have not been executed by the agent. Runtime verification is outstanding. Visual acceptance is outstanding. Static inspection and the source changes above are completed only for the listed paths.

## Outstanding requirements

The corrective implementation remains incomplete. Outstanding work includes independent per-settlement terrain/chunk assets, complete semantic floor and entrance definitions, constrained terrace generation, connected drainage design, migration of legacy worlds without a saved regional route plan (a first refit still reconstructs this plan), full geometric and cart/pedestrian connectivity diagnostics, per-settlement evidence reports, all requested diagnostic overlays, and proven idempotency of regenerated infrastructure assets. The original timestamped ContourWorks asset folders still accumulate assets. New builds and subsequent refits persist and reuse regional-streets.json; local approaches are derived again. Provisional grading corridors can differ from final approach routes. The regional grid remains 6 x 4 terrain objects; a scene containing a different count is rejected before refit rather than silently modifying authored geography.

The current data checker does not verify building or gate contact, staircase continuity, collision-to-rendered-surface agreement, grass coverage, navmesh reachability or gameplay-reference preservation. No report or log from that checker should be interpreted as settlement acceptance.
