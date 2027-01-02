# Separate building floor materials

Run **Covenant > World > Apply Separate Floor Materials** with GameWorld open, then save GameWorld after the command finishes.

- Residential ground floors, upper-storey planks and stair treads use `floor_boards`.
- Civic and other masonry ground floors use `floor_stone`, derived from the existing cobblestone paving maps.
- Burned floorboards use `floor_charred_boards`.

These are independent material assets under `Assets/World/Generated/Materials`. Floor timber has its own tint, grain scale, normal strength and smoothness, separate from structural timber and walls. Existing photographic albedo/normal/PBR maps are reused where assigned on the source material. Floor materials use Standard shading rather than the exterior wall weather/grime shader. Existing floor material edits are retained on later runs.

The design registry records explicit floor planes and their rectangular bounds. The command moves matching upward-facing floor triangles into appended material submeshes. It retains all vertex positions, vertex attributes, UVs, triangle geometry and existing non-floor material indices. It does not regenerate the building silhouette, roof, furniture, doorway, stairs or terrain. MeshCollider geometry remains the same.

The update covers generated building prefabs, their canonical source meshes, compatible cloth/bevel variants, and generated mesh variants actually used by loaded building instances. Material-slot arrays are expanded on prefabs and loaded renderers while preserving their original wall/material overrides. Stale unused variants with incompatible material counts are skipped; a mismatch between the active prefab and its canonical source is reported before applying changes.

New building generation and explicit building-interior/upper-storey upgrades use the same floor-plane partitioning. Furniture meshes have no floor-plane annotations, so beds and tables retain their materials.

The command prepares mesh previews and the triangle count before confirmation. It saves the current scene before copying recovery files to `Logs/BuildingFloorMaterials/<timestamp>/`, mirroring the scene, modified mesh assets and prefab paths. It then creates missing floor materials, updates assets in place, and leaves GameWorld marked for saving with its material-slot changes. Partial failures can be recovered from those copies with Unity closed. Original mesh/prefab GUIDs are retained.

No world assembly, settlement refit, terrain repaint or cloth regeneration is required.
