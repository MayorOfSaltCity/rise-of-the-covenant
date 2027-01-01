# Building surface and stale mesh repair

The checked-in GameWorld had 498 obsolete mesh overrides (249 generated building instances) that pointed at the original CityCloth *_Rigid meshes. The current prefab material order is different after interior upgrades; for example EmberHouse0's old mesh contains an extra door-material submesh before the timber submesh. This assigned lamp emission to timber and other wrong textures. The scene now inherits the current prefab render and collider meshes instead, preserving placements, terrain, custom meshes and prefab identities.

The existing built-in Covenant/Building Wear shader now ray-marches the packed masonry height map in tangent space. Albedo, normals and the PBR mask share the displaced UV, the ray fades at distance, and recessed joints receive additional occlusion. Plaster stays a continuous porous material; timber retains its grain and non-metallic response. Material setup preserves existing textures when changing shaders and explicitly selects masonry, plaster or timber response. No new texture imports or authored geometry changes are necessary.

For a locally saved scene with the same stale references: open GameWorld in Edit mode, run Covenant > World > Repair Building Materials, and save the scene. This rebinds canonical generated wall/wood maps and reverts only same-key generated mesh overrides; it does not modify custom mesh objects. Interior upgrades and the cloth retrofit also repair obsolete mesh overrides. City cloth rebuilds now use the prefab's current mesh rather than hard-coding the original *_Rigid asset and include furnishings in the LOD list.

Relief is shading, not displaced collider or individual brick geometry. The existing generated cloth, lighting and terrain assets remain unchanged.
