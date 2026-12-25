# Covenant geography v2

## What changed

The 24 canonical R16 tiles are regenerated from the original Covenant DEM at `404f1677ac4557b1ef9c1ec26872c2b9b8970be8`. Neither a third-party heightmap nor a NURBS surface is used. The old Gaussian geography generator is now an R16 importer. The same source is used by full world assembly and the independent geography preview.

- Spatially coherent deformation roughens coastlines without deliberately relocating civilizations or changing map dimensions or sea level. A bounded irregular coastal falloff ensures the landmasses do not end at rectangular map edges.
- Multiscale directional relief creates connected ridges and spurs.
- Priority-flood drainage routing accumulates runoff; stream-power incision, hydraulic particle erosion/deposition and thermal material transport produce branching valleys.
- Authored settlement and harbor anchors are constrained. The main river and tributary corridor remain reserved; their existing engineered channel and crossings are protected when upgrading the populated scene.
- The authored volcanic crater and historical lava-flow channels from PR #8 are preserved exactly within 160 m of (600, 1624), with a smooth transition out to 230 m. The crater floor remains 126.0 m and the east rim 161.5 m. The rest of the revised DEM is unchanged.
- Tile boundaries share the exact same quantized samples. All 24 tiles are 257 × 257, 2 m spacing, unsigned little-endian 16-bit, south-to-north. The full DEM is 1537 × 1025, width 3072 m, length 2048 m, sea 18 m, vertical scale 180 m.

## Visual and numeric checks

Open `Assets/World/Heightmaps/topography.png` (5 m contour intervals and heavier 25 m intervals), `relief.png` (shaded relief), and `heightmap.png` (16-bit grayscale, north at top). `Design/Geography` contains the same updated height and contour files. Blue is water; tan is coastal; greens are lowland and wooded terrain; brown/light grey indicate uplands. Maps depict the canonical DEM before in-scene road/river/settlement blending.

| Measurement (base DEM, land above 18 m) | Old | New |
| --- | ---: | ---: |
| Land share of map | 58.7% | 58.3% |
| Land with slopes below 5° | 52.5% | 23.9% |
| Land with slopes below 10° | 81.7% | 54.0% |
| Land with slopes above 25° | 1.7% | 8.8% |
| Highest point | 163.8 m | 163.8 m |

These measurements use central differences of the 2 m elevations, excluding the one-sample outer border. They establish greater topographic variety, not a guarantee of runtime traversability.

## Existing GameWorld — settlement refit

For the complete revised world, use **Covenant > World > Refit Settlements to Landscape** (see [settlement-contours.md](settlement-contours.md)). This applies the canonical terrain including the original volcano and fits buildings, routes and stairs to the landscape. The older terrain-only command below deliberately retains the settlement platforms; use it only when retaining those surfaces is intended.

### Optional terrain-only upgrade

1. Open Unity 6000.0.85f2, allow import and compilation to finish, then open `Assets/Scenes/GameWorld.unity` and save any pending changes.
2. Run **Covenant > World > Apply Revised Terrain (Keep Settlements)**. Do not run Assemble World on your populated scene. The upgrade verifies the existing 24 tiles and matching edge samples before changing terrain.
3. The command creates backups of the original TerrainData files under ignored `Logs/TerrainUpgrade/<timestamp>/`. It updates the existing terrain asset GUIDs, blends the old terrain at road and building footprints, fields, river corridor, bridges and known character controller/agent locations, and adjusts natural paint and existing tree placement. No settlement, road, player, quest or NPC hierarchy is generated or deleted.
4. Review the volcano, ports, river crossings, farms, roads and city slopes in the actual scene. Run Covenant > World > Regenerate Forests if you need new trees on changed land. Re-bake surface bounce if stored. Run gameplay/terrain/navigation verification before merging. If the import or update fails, close Unity and restore the original TerrainData files from the timestamped backup.

The generated terrain assets retain the previous authored volcano sculpt until the refit or terrain-only command applies the revised R16 terrain. These commands preserve scene object identities.

## Reproducing the source DEM

`node scripts/Generate-Geography.mjs <original-r16-directory> <empty-output-directory>`

Use original source tiles from `404f1677ac4557b1ef9c1ec26872c2b9b8970be8`, not already-eroded tiles. The script is deterministic, uses only Node's built-in modules, and refuses to overwrite its input. Output includes the R16 tiles, grayscale PNG, 5 m contour preview and shaded relief. This is synthetic geological-style terrain, not a survey of an actual planet.

