# High-resolution settlement TerrainData

Regional TerrainData overwrites are intentional. The existing 24 Terrain objects and their TerrainData asset GUIDs remain in place. Tiles intersecting measured building mesh bounds plus a 24 m transition margin are increased from 257 samples (2 m spacing) to 1025 samples (0.5 m spacing). The optional 2049-sample command gives 0.25 m spacing over the affected tiles. This is tile-level resolution selection, not adaptive quarter-metre patches.

## Generate locally

Open GameWorld and run **Covenant > World > Refit Settlements to Landscape**. The existing refit prepares buildings, foundations, routes and regional elevations, then automatically calls the high-resolution pass. New-world assembly calls the same pass. Refit accepts 257, 1025 and 2049-sample tiles, samples their old elevations at the original 2 m knots for its regional preservation corridors, and recreates high-resolution output each time.

After the initial refit, **Covenant > World > Generate Settlement Terrain (0.5 m)** and **Generate Settlement Terrain (0.25 m)** rebuild only the fine terrain from the persisted baseline and street inputs. They do not repeat building relocation or settlement generation. The equivalent batch entry points are CovenantSettlementTerrain.Generate and CovenantSettlementTerrain.GenerateFine.

The generated persistent assets live under Assets/World/SettlementContours: a regional TerrainData baseline per tile and streets.json with the established route segments and widths. Baselines refresh during assembly/refit, and remain unchanged during an independent rebuild. Active high-resolution elevation is stored in the original regional TerrainData assets under Assets/World/Generated/Terrain. Commit the locally generated assets and GameWorld scene after reviewing them.

Backups of the saved scene and active terrain assets are written to Logs/SettlementContours/<timestamp> before the fine pass changes elevations. The existing refit also retains its earlier full refit backup. Generation saves assets; if interrupted, restore scene and TerrainData from the appropriate backup before retrying.

## Elevation and consumers

Fine samples begin with bilinear sampling of the baseline. The existing routed street segments add a bounded convex crown, up to 4 cm, to actual elevation samples. Crown strength blends to zero around measured building footprints and entrance aprons, at settlement margins, and within 4 m of tile boundaries. Original tile border elevations are retained. There is no independent overlay mesh or duplicate collider.

Existing TerrainCollider components use exactly the same TerrainData as the visible terrain. Existing terrain height queries and PopulationNavigation's physics-collider collection therefore consume the fine surface. PopulationNavigation builds its camera-local NavMesh through its existing runtime lifecycle; this command does not introduce a second navigation system or execute a runtime navigation check.

Tile size, Terrain objects, alphamap authoring and building instances remain in the existing architecture. Unity Terrain's native terrain patch LOD remains enabled; heightmapPixelError is set to 2. Fine elevation payload alone is about 4 MiB per 1025 tile or 16 MiB per 2049 tile, before Unity's native/collider copies. Baseline copies add further memory and storage.

## Inspect locally

**Covenant > World > Check Settlement Terrain Data** checks resolution, unique tile data, collider/data identity, mixed-resolution boundary continuity and the elevation displacement budget against saved baselines. It reads the current scene and does not run a Unity test suite.

**Export Settlement Elevation Contours** writes per-settlement PNGs to Logs/SettlementElevationContours. They sample persisted TerrainData: black lines mark current 1 m contour crossings, blue marks baseline contours, orange marks displacement greater than 5 mm. These are elevation previews; building, road, stair, retaining-wall and drainage overlays are not yet provided.

## Scope

This implements high-resolution TerrainData generation and actual bounded road-crown elevation edits, integrated with the existing refit. It does not complete the broader infrastructure specification. In particular, the existing coarse regional planner still determines routes and plot placement before refinement; excavation, engineered gutters, new retaining structures, entrance metadata, cart/pedestrian connectivity validation and full infrastructure previews require further implementation. Increasing sampling resolution does not invent new natural terrain measurements. Existing baseline relief is interpolated, and only the bounded crown supplies new local elevation geometry.

The older Apply Revised Terrain (Keep Settlements) command expects 257-sample terrain. Use Refit Settlements to Landscape for worlds with this high-resolution output.
