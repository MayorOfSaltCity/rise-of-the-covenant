# Material realism: stages 23–33

Implementation on `fix/material-realism-pass`, following the issues recorded in “Check Optimization Branch”.

## Stages 23–26: assembly and terrain integration

- `TerrainFootprintActor` in `Covenant.Runtime` bridges population presentation to weathering. Weathering references Runtime directly and no longer references the predefined-assembly population types.
- The primary terrain shader selects the Covenant distant and additive dependencies. Near and distant rendering share snow thresholds, spatial noise, depression retention, colour, wetness and smoothness. Distant rendering omits footprint, ripple and grain detail.
- Height masks are explicitly bound as a shared, linear R8 texture array. Blue-channel height and its layer remapping are extracted from the existing packed masks. Layers without height maps use neutral height.
- The primary pass samples slices 0–3; the additive pass samples 4–7. Both use Unity's actual splat UVs and normalized painted weights, retaining final colour/G-buffer pass weighting. Binding rejects more than eight layers before generating height assets. Texture arrays require shader model 3.5 and compatible hardware.
- Arrays are shared by ordered terrain-layer asset identities, rather than duplicated for every tile. A 2048² eight-layer R8 array with mipmaps occupies approximately 42.7 MiB before platform overhead; its CPU-readable copy is discarded after construction.

## Stages 27–29: footprint CPU, GPU and memory costs

- Presentation lifecycle registration replaces the once-per-second population scene search. The player is observed first, with at most 64 tracked actors per update. Hidden, disabled and evicted population bodies unregister.
- The field remains 512² over 48 metres, updated at 0.15-second intervals. Only occupied 32² tiles are faded. Empty fields can change origin without copying or uploading pixels.
- Capable GPUs receive changed 32² R8 tiles. More than 32 dirty tiles use one full R8 upload/copy to bound API calls. Devices without cross-type texture copies use the full R8 path. Unchanged fields upload nothing.
- CPU field and scroll buffers use 512 KiB together, down from 2 MiB of RGBA buffers. The retained full-upload texture adds a 256 KiB readable copy; the main GPU field and full-upload texture are 256 KiB each, with small tile staging buffers. These are storage calculations, not measured process memory or frame-time results.
- A full upload is 256 KiB instead of 1 MiB; a sparse tile upload carries 1 KiB. Field shifts and dense changes still require a full transfer.
- Four neighbouring footprint samples are gated by a nonzero footprint, the enabled region, weather and screen-space detail. The distant shader excludes footprint sampling entirely.
- Tracking uses value types and a concrete registry enumerator. Mask resources are released on destruction, globals are disabled when no player/weather is available, and a lost render texture is repopulated.

## Stages 30–31: HD assets and terrain material persistence

- Full world assembly retains the generated directory. Materials, procedural layers and regional TerrainData are updated in place, retaining their asset GUIDs. HD protection recognizes imported normal and mask assignments as well as albedo, preserving selected roof variants and packed maps.
- Assembly retains existing per-tile weather materials and refreshes depression/height bindings after the final terrain operations. Settlement refitting refreshes the same bindings before saving. The shared terrain material also uses the Covenant shader.
- Applying HD terrain maps sets diffuse-alpha smoothness and refreshes bindings. Rebinding updates shared height array assets and per-tile material assets without replacing their identities.
- This patch changes source and asset metadata only. It does not rewrite the authored scene, terrain data, meshes, prefabs or imported HD texture settings.

## Stage 32: fabric maps

The city fabric shader exposes normal strength and linear roughness, converts roughness to smoothness, and uses the normal map keyword. Hessian maps share albedo UV scale/offset. Heraldic banner textures remain assigned.

`Covenant > World > Apply City Fabric Maps` updates existing awning materials without rebuilding meshes, changing cloth constraints or regenerating banners. `Rebuild City Cloth` also binds the maps when producing new materials.

## Stage 33: integration review and activation

Static review covered the assembly boundary, primary/additive/distant shader contracts against the installed Unity terrain include, map channels/import metadata, resource names, asset identities and rebuild call sites. The numerical budgets above describe the implementation; they do not establish a measured performance improvement or merge readiness.

For the existing GameWorld, use:

1. `Covenant > World > Generate Terrain Depression Masks`.
2. `Covenant > World > Bind Terrain Weather Materials`, then save GameWorld.
3. `Covenant > World > Apply City Fabric Maps`.

The HD terrain apply command also refreshes terrain bindings. Rebind after changing terrain layer ordering or packed height masks. Full assembly and settlement refitting perform their own refresh after changing terrain.

Footprints retain their original movement-based stepping; skeletal foot contact is a separate enhancement. Cloth collision against timber remains a separate geometry/physics task. Weather is shaded on the terrain itself, with no duplicate weather mesh or terrain displacement introduced here.
