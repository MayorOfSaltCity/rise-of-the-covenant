# Construction geometry dressing

Open `Assets/Scenes/GameWorld.unity`, then choose **Covenant > World > Add Realistic Construction Geometry**. Save the scene when satisfied. The command selects its generated root and reports the number of earth patches and storage props in the Console.

The pass adds irregular, collidable earth and rock buildup along low structural walls, foundation edges and the sides of terrain-following stone stairs. It samples the existing terrain for the buried outer rims and reuses local terrain textures, with occasional exposed rock surfaces. It also places paired barrels, crates and wooden boxes against walls in alleys enclosed by a second building.

Saved street widths and authored entrance approaches exclude placements. Alley dressing reserves a central 1.8 m passage, including allowance for dressing on both sides. Uneven prop sites, water, overlapping objects and narrow gaps are skipped. Storage is limited to six objects per building and 500 for the world.

Earth is grouped by material into 32 m spatial chunks with mesh colliders and rendering LODs. Props use shared imported meshes, the existing Built-in material conversion, simple box colliders and rendering LODs. No runtime placement component is added.

The command replaces only `Trivium World/Construction dressing (generated)` after completing a new staging pass. It supports a single scene Undo operation. Existing terrain heights, paint, buildings, foundation/stair meshes, settlement dressing and rendering settings remain intact. New mesh and material assets live beneath `Assets/World/Generated/ConstructionDressing/Pass_*`. Previous pass assets remain available for Undo and previously saved scenes.

Run the command again after changing settlement positions or rebuilding terrain, foundations or stairs. The command leaves the active scene open and marks it modified; it does not save or reopen the scene automatically.
